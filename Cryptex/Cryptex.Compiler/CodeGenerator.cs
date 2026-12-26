using System.Numerics;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;

namespace Cryptex.Compiler;

/// <summary>Writes the chunk of one function, after <see cref="KindResolver" /> accepted the program.</summary>
internal sealed class CodeGenerator
{
    private sealed class Label
    {
        public int Target = -1;
        public readonly List<(int Index, OpCodes Code)> References = [];
    }

    private readonly record struct LoopLabels(Label Break, Label Continue);

    // A failed check inside of the function jumps to one of these after its end, so that the normal way stays short.
    private readonly record struct Failure(Label Label, ErrorCodes Code, CodeLocation Location);

    private readonly ScriptChunkComposer m_code;
    private readonly ScriptParts m_parts;
    private readonly int m_highestSlot;
    private readonly List<Failure> m_failures = [];
    private readonly SlotAllocator m_slots = new();
    private readonly Dictionary<Variable, int> m_variables = [];
    private readonly Stack<LoopLabels> m_loops = new();
    private readonly List<Label> m_labels = [];
    private CodeLocation m_location;
    // The temporary slots before this one belong to an expression that contains the statement.
    private int m_firstTemporary;
    private ValueKind? m_resultKind;

    private CodeGenerator(string name, ScriptParts parts, int highestSlot)
    {
        m_code = new ScriptChunkComposer(name);
        m_parts = parts;
        m_highestSlot = highestSlot;
    }

    /// <exception cref="ScriptCompileException">The function needs too many slots.</exception>
    internal static ScriptChunk Generate(Function function, ScriptParts parts, int highestSlot)
    {
        var generator = new CodeGenerator(parts.NameOf(function), parts, highestSlot)
        {
            m_location = function.Location,
            m_resultKind = function.ResultKind
        };
        // The first slots, where a call puts the arguments.
        foreach (var parameter in function.Parameters)
            generator.SlotOf(parameter);
        foreach (var statement in function.Body)
            generator.Write(statement);

        // Also what jumps past the last statement land on.
        generator.Emit(OpCodes.Ret);
        generator.WriteFailures();
        generator.PatchJumps();
        return generator.m_code.Build();
    }

    private void Write(Statement statement)
    {
        Operators.EnsureStack(statement);
        Locate(statement);
        switch (statement)
        {
            case Evaluate evaluate:
                Load(evaluate.Expression);
                ReleaseTemporary();
                break;
            case Block block:
                foreach (var child in block.Statements)
                    Write(child);
                break;
            case If branch:
                WriteIf(branch);
                break;
            case Loop loop:
                WriteLoop(loop);
                break;
            case ForEach loop:
                WriteForEach(loop);
                break;
            case Return result:
                if (result.Value is not null)
                    Emit(OpCodes.Res, Slot(Load(result.Value, m_resultKind!)));
                ReleaseTemporary();
                Emit(OpCodes.Ret);
                break;
            case Break:
                Jump(OpCodes.Jmp, m_loops.Peek().Break);
                break;
            case Continue:
                Jump(OpCodes.Jmp, m_loops.Peek().Continue);
                break;
            case Print print:
                Emit(OpCodes.Print, Slot(Load(print.Value)));
                ReleaseTemporary();
                break;
            case Fail fail:
                Emit(OpCodes.Crash, Constant((int)fail.Error));
                break;
            case Exit exit:
                Emit(OpCodes.Exit, m_parts.Constants.Get(VMValue.FromInteger(exit.Code)));
                break;
            default:
                throw new ArgumentException($"{statement.GetType().Name} is unknown.");
        }
    }

    private void WriteIf(If branch)
    {
        var otherwise = NewLabel();
        Test(branch.Condition, false, otherwise);
        Write(branch.Then);

        if (branch.Otherwise is null)
        {
            Mark(otherwise);
            return;
        }

        var end = NewLabel();
        Locate(branch);
        Jump(OpCodes.Jmp, end);
        Mark(otherwise);
        Write(branch.Otherwise);
        Mark(end);
    }

    private void WriteLoop(Loop loop)
    {
        var top = NewLabel();
        var next = NewLabel();
        var end = NewLabel();

        Mark(top);
        if (loop is { Condition: not null, ChecksFirst: true })
            Test(loop.Condition, false, end);

        m_loops.Push(new LoopLabels(end, next));
        Write(loop.Body);
        m_loops.Pop();

        Mark(next);
        // Repeated after the nested statement, because a location holds until the next one.
        Locate(loop);
        if (loop.Update is not null)
            Write(loop.Update);

        if (loop is { Condition: not null, ChecksFirst: false })
        {
            Locate(loop.Condition);
            Test(loop.Condition, true, top);
        }
        else
        {
            Jump(OpCodes.Jmp, top);
        }

        Mark(end);
    }

    private void WriteForEach(ForEach loop)
    {
        var top = NewLabel();
        var next = NewLabel();
        var end = NewLabel();

        // Not temporary, because the body needs these slots for its own temporary values.
        var list = TakeForVariable();
        var index = TakeForVariable();
        Emit(OpCodes.Load, Slot(list), Slot(Load(loop.List)));
        Emit(OpCodes.Load, Slot(index), Constant(0));
        ReleaseTemporary();

        Mark(top);
        Emit(OpCodes.Cmp, Slot(index), Slot(LoadListLength(list)));
        Jump(OpCodes.Jge, end);
        var elements = TakeTemporary();
        Emit(OpCodes.ArrAccess, Slot(elements), Slot(list), Constant(0));
        Emit(OpCodes.ArrAccess, Slot(SlotOf(loop.Item)), Slot(elements), Slot(index));
        ReleaseTemporary();

        m_loops.Push(new LoopLabels(end, next));
        Write(loop.Body);
        m_loops.Pop();

        Mark(next);
        Locate(loop);
        Emit(OpCodes.Inc, Slot(index));
        Jump(OpCodes.Jmp, top);
        Mark(end);
    }

    /// <summary>Evaluates into a temporary slot that nothing else uses, so an instruction may overwrite it.</summary>
    private int Load(Expression expression)
    {
        Operators.EnsureStack(expression);
        switch (expression)
        {
            case Constant constant:
                return Load(constant.Value);
            case Nil:
                return Load(VMValue.Undefined);
            case VariableValue value:
                return Copy(value.Variable);
            case Unary unary:
            {
                var slot = Load(unary.Operand);
                if (unary.Operator is not UnaryOperator.Plus)
                    Emit(unary.Operator is UnaryOperator.Negate ? OpCodes.Neg : OpCodes.Not, Slot(slot));
                return slot;
            }
            case Binary binary:
            {
                if (binary is { Left: Text { IsForJoining: true } leftText, Right: Text { IsForJoining: true } rightText })
                {
                    // Both values first, because the conversion to a text can fail.
                    var leftValue = Load(leftText.Value);
                    var rightValue = Load(rightText.Value);
                    var joined = LoadText(leftText, leftValue);
                    Emit(OpCodes.StrAppend, Slot(joined), Slot(LoadText(rightText, rightValue)));
                    return joined;
                }

                // The same for an integer that becomes a float, but only a missing value can fail there.
                var isLate = binary.Left.MayBeNil && binary.Kind == ValueKind.Float && binary.Left.Kind == ValueKind.Integer;
                var left = isLate ? Load(binary.Left) : Load(binary.Left, binary.Kind!);
                var right = Load(binary.Right, binary.Kind!);
                if (isLate)
                    ToFloat(left, binary);
                if (binary.Kind == ValueKind.String)
                {
                    Emit(OpCodes.StrAppend, Slot(left), Slot(right));
                    return left;
                }

                switch (binary.Operator)
                {
                    case BinaryOperator.FloorDivide:
                        return FloorDivide(left, right, binary.Kind!);
                    case BinaryOperator.FloorRemainder:
                        return FloorRemainder(left, right, binary);
                    default:
                        Emit(Operators.FindOpCode(binary.Operator is BinaryOperator.DivideToFloat ? BinaryOperator.Divide : binary.Operator, binary.Kind!)!.Value,
                            Slot(left), Slot(right));
                        return left;
                }
            }
            case Assignment assignment:
            {
                var slot = Load(assignment.Value, assignment.Variable.Kind!);
                Emit(OpCodes.Load, Slot(SlotOf(assignment.Variable)), Slot(slot));
                return slot;
            }
            case Step step:
                return LoadStep(step);
            case Sequence sequence:
                foreach (var effect in sequence.Effects)
                    LoadAndForget(effect);
                return Load(sequence.Value);
            case Compound compound:
                return LoadCompound(compound);
            case Slice slice:
                return LoadSlice(slice);
            case Call call:
                return LoadCall(call);
            case HookCall call:
                return LoadHookCall(call);
            case NewList list:
                return LoadNewList(list);
            case Element element:
                return LoadElement(element);
            case SetElement change:
                return LoadSetElement(change);
            case Length length:
                return LoadLength(length);
            case Append append:
                return LoadAppend(append);
            case RemoveLast remove:
                return LoadRemoveLast(remove);
            case RemoveAt remove:
                return LoadRemoveAt(remove);
            case FilledList list:
            {
                var count = Load(list.Count);
                return EmitCall(m_parts.Library.Use(RuntimeLibrary.FILL), count, Load(list.Value, ((ListKind)list.Kind!).Element!));
            }
            case Conditional conditional:
                return LoadConditional(conditional);
            case Choice choice:
                return LoadChoice(choice);
            case Text text:
                return LoadText(text, Load(text.Value));
            case TextPart part:
            {
                return EmitCall(m_parts.Library.Use(RuntimeLibrary.TEXT_PART), LoadFilled(part.Value, part.First, part.Last));
            }
            case Shift64 shift:
            {
                return EmitCall(m_parts.Library.Use(RuntimeLibrary.SHIFT), LoadFilled(shift.Value, shift.Count));
            }
            case Floor floor:
            {
                var value = LoadFilled(floor.Value)[0];
                return floor.Value.Kind == ValueKind.Float ? FloorOf(value) : value;
            }
            case InsertAt insert:
                return LoadInsertAt(insert);
            case Conversion conversion:
                return LoadConversion(conversion);
            case Wrap wrap:
                return LoadWrap(wrap);
            case RangeCheck check:
            {
                var value = Load(check.Value);
                Emit(OpCodes.Cmp, Slot(value), Slot(Load(VMValue.FromInteger(check.Lowest))));
                Jump(OpCodes.Jls, FailWith(ErrorCodes.VM2041_NumberOutsideTypeRange, check));
                Emit(OpCodes.Cmp, Slot(value), Slot(Load(VMValue.FromInteger(check.Highest))));
                Jump(OpCodes.Jgr, FailWith(ErrorCodes.VM2041_NumberOutsideTypeRange, check));
                return value;
            }
            case CharacterCode code:
            {
                var text = Load(code.Text);
                Emit(OpCodes.StrChar, Slot(text), Slot(text), Slot(Load(code.Index)));
                Jump(OpCodes.JErr, FailWith(ErrorCodes.VM2031_StringPositionOutOfRange, code));
                return text;
            }
            default:
                return LoadBoolean(expression);
        }
    }

    private int Load(Expression expression, ValueKind wanted)
    {
        if (wanted == ValueKind.Float && Operators.IsIntegerConstant(expression))
            return Load(VMValue.FromFloat((decimal)((Constant)expression).Value.AsInteger()));

        var slot = Load(expression);
        if (wanted == ValueKind.String && expression.Kind!.IsNumber)
            Emit(OpCodes.NumStr, Slot(slot), Slot(slot));
        else if (wanted == ValueKind.Float && expression.Kind == ValueKind.Integer)
            ToFloat(slot, expression);
        return slot;
    }

    private void ToFloat(int slot, Node node)
    {
        Emit(OpCodes.IToF, Slot(slot));
        Jump(OpCodes.JErr, FailWith(ErrorCodes.VM2040_IntegerOutsideFloatRange, node));
    }

    // For a chunk of the library, which would fail without a line of the source if the value is missing.
    private int[] LoadFilled(params Expression[] expressions)
    {
        var slots = expressions.Select(Load).ToArray();
        for (var i = 0; i < slots.Length; i++)
            CheckFilled(slots[i], expressions[i]);
        return slots;
    }

    /// <summary>Stops the script if a number or string is missing.</summary>
    private void CheckFilled(int slot, Expression expression)
    {
        if (!expression.MayBeNil)
            return;

        if (expression.Kind == ValueKind.String)
            Emit(OpCodes.StrLen, Slot(TakeTemporary()), Slot(slot));
        else
            Emit(OpCodes.Cmp, Slot(slot), Slot(slot));
    }

    /// <summary>Jumps if the value of an expression, which is in <paramref name="slot" />, is missing.</summary>
    private void JumpIfNil(int slot, Expression expression, Label target)
    {
        if (!expression.MayBeNil)
            return;

        var kind = TakeTemporary();
        Emit(OpCodes.Type, Slot(kind), Slot(slot));
        Emit(OpCodes.Cmp, Slot(kind), Slot(Load(VMValue.FromInteger((int)VMValueKind.Undefined))));
        Jump(OpCodes.Jeq, target);
    }

    private void JumpIfFalsy(int slot, Expression expression, bool isEmptyFalse, Label target)
    {
        JumpIfNil(slot, expression, target);
        var kind = expression.Kind!;
        if (kind == ValueKind.Nil || (kind != ValueKind.Boolean && !isEmptyFalse))
            return;

        var tested = slot;
        if (kind is ListKind)
        {
            tested = LoadListLength(slot);
        }
        else if (kind == ValueKind.String)
        {
            tested = TakeTemporary();
            Emit(OpCodes.StrLen, Slot(tested), Slot(slot));
        }

        Emit(OpCodes.Cmp, Slot(tested), Slot(Load(kind == ValueKind.Float ? VMValue.FromFloat(0m) : VMValue.FromInteger(0))));
        Jump(OpCodes.Jeq, target);
    }

    private int LoadCompound(Compound compound)
    {
        var (first, location) = (m_firstTemporary, m_location);
        m_firstTemporary = m_slots.MarkTemporary();
        foreach (var statement in compound.Statements)
            Write(statement);
        m_firstTemporary = first;
        Locate(location);
        return Load(compound.Value);
    }

    private int LoadSlice(Slice slice)
    {
        var value = Load(slice.Value);
        var first = Load(slice.First);
        var last = Load(slice.Last);
        var isList = slice.Value.Kind is ListKind;
        int length;
        if (isList)
        {
            length = LoadListLength(value);
        }
        else
        {
            length = TakeTemporary();
            Emit(OpCodes.StrLen, Slot(length), Slot(value));
        }

        first = EmitCall(m_parts.Library.Use(RuntimeLibrary.SLICE_BOUND), first, length, Load(VMValue.FromInteger(0)));
        last = EmitCall(m_parts.Library.Use(RuntimeLibrary.SLICE_BOUND), last, length, length);
        var isInOrder = NewLabel();
        Emit(OpCodes.Cmp, Slot(first), Slot(last));
        Jump(OpCodes.Jle, isInOrder);
        Emit(OpCodes.Load, Slot(last), Slot(first));
        Mark(isInOrder);
        if (isList)
            return EmitCall(m_parts.Library.Use(RuntimeLibrary.PART), value, first, last);

        Emit(OpCodes.StrSub, Slot(value), Slot(value), Slot(first), Slot(last));
        return value;
    }

    private int LoadChoice(Choice choice)
    {
        var result = TakeTemporary();
        var end = NewLabel();
        if (choice.IsAnd)
        {
            Emit(OpCodes.Load, Slot(result), Slot(Load(choice.Left)));
            JumpIfFalsy(result, choice.Left, choice.IsEmptyFalse, end);
        }
        else
        {
            var otherwise = NewLabel();
            LoadTruthy(choice.Left, choice.IsEmptyFalse, result, otherwise);
            Jump(OpCodes.Jmp, end);
            Mark(otherwise);
        }

        Emit(OpCodes.Load, Slot(result), Slot(Load(choice.Right)));
        Mark(end);
        return result;
    }

    /// <summary>Loads a value into a slot, or jumps if it counts as false.</summary>
    private void LoadTruthy(Expression value, bool isEmptyFalse, int result, Label otherwise)
    {
        Operators.EnsureStack(value);
        if (value is Choice { IsAnd: true } choice)
        {
            JumpIfFalsy(Load(choice.Left), choice.Left, isEmptyFalse, otherwise);
            LoadTruthy(choice.Right, isEmptyFalse, result, otherwise);
            return;
        }

        Emit(OpCodes.Load, Slot(result), Slot(Load(value)));
        JumpIfFalsy(result, value, isEmptyFalse, otherwise);
    }

    private int LoadText(Text text, int value)
    {
        var kind = text.Value.Kind!;
        if (text.IsForJoining)
            CheckFilled(value, text.Value);
        if (kind == ValueKind.String && (text.IsForJoining || !text.Value.MayBeNil))
            return value;

        var result = TakeTemporary();
        Emit(OpCodes.Load, Slot(result), m_parts.Constants.Get(VMValue.FromString(text.Style.Nil)));
        var end = NewLabel();
        if (!text.IsForJoining)
            JumpIfNil(value, text.Value, end);

        if (kind == ValueKind.Boolean)
        {
            Emit(OpCodes.Load, Slot(result), m_parts.Constants.Get(VMValue.FromString(text.Style.False)));
            Emit(OpCodes.Cmp, Slot(value), Slot(Load(VMValue.FromInteger(0))));
            Jump(OpCodes.Jeq, end);
            Emit(OpCodes.Load, Slot(result), m_parts.Constants.Get(VMValue.FromString(text.Style.True)));
        }
        else if (kind == ValueKind.Integer)
        {
            Emit(OpCodes.NumStr, Slot(result), Slot(value));
        }
        else if (kind == ValueKind.Float)
        {
            var digits = Load(VMValue.FromInteger(BigInteger.Pow(10, text.Style.Digits - 1)));
            var exponent = Load(VMValue.FromInteger(text.Style.ExponentFrom));
            Emit(OpCodes.Load, Slot(result), Slot(EmitCall(m_parts.Library.Use(RuntimeLibrary.FLOAT_TEXT), value, digits, exponent)));
        }
        else if (kind == ValueKind.String)
        {
            Emit(OpCodes.Load, Slot(result), Slot(value));
        }

        Mark(end);
        return result;
    }

    /// <summary>Rounds a float down to an integer.</summary>
    private int FloorOf(int value)
    {
        var result = TakeTemporary();
        Emit(OpCodes.Load, Slot(result), Slot(value));
        Emit(OpCodes.FToI, Slot(result));
        var whole = TakeTemporary();
        Emit(OpCodes.Load, Slot(whole), Slot(result));
        Emit(OpCodes.IToF, Slot(whole));

        var end = NewLabel();
        Emit(OpCodes.Cmp, Slot(whole), Slot(value));
        Jump(OpCodes.Jle, end);
        Emit(OpCodes.Dec, Slot(result));
        Mark(end);
        return result;
    }

    private int FloorDivide(int left, int right, ValueKind kind)
    {
        if (kind == ValueKind.Float)
        {
            Emit(OpCodes.DivF, Slot(left), Slot(right));
            var result = FloorOf(left);
            Emit(OpCodes.IToF, Slot(result));
            return result;
        }

        var quotient = TakeTemporary();
        Emit(OpCodes.Load, Slot(quotient), Slot(left));
        Emit(OpCodes.Div, Slot(quotient), Slot(right));
        Emit(OpCodes.Mod, Slot(left), Slot(right));
        var end = NewLabel();
        JumpIfSameSign(left, right, end);
        Emit(OpCodes.Dec, Slot(quotient));
        Mark(end);
        return quotient;
    }

    private int FloorRemainder(int left, int right, Binary binary)
    {
        if (binary.Kind == ValueKind.Float)
        {
            var quotient = TakeTemporary();
            Emit(OpCodes.Load, Slot(quotient), Slot(left));
            Emit(OpCodes.DivF, Slot(quotient), Slot(right));
            var whole = FloorOf(quotient);
            Emit(OpCodes.IToF, Slot(whole));
            Emit(OpCodes.MulF, Slot(whole), Slot(right));
            Emit(OpCodes.SubF, Slot(left), Slot(whole));
            return left;
        }

        Emit(OpCodes.Mod, Slot(left), Slot(right));
        var end = NewLabel();
        if (binary.Right is Constant { Value: var divisor } && divisor.AsInteger().Sign > 0)
        {
            Emit(OpCodes.Cmp, Slot(left), Slot(Load(VMValue.FromInteger(0))));
            Jump(OpCodes.Jge, end);
        }
        else
        {
            JumpIfSameSign(left, right, end);
        }

        Emit(OpCodes.Add, Slot(left), Slot(right));
        Mark(end);
        return left;
    }

    // Also if the remainder is 0, which needs no correction either.
    private void JumpIfSameSign(int remainder, int divisor, Label target)
    {
        var zero = Load(VMValue.FromInteger(0));
        Emit(OpCodes.Cmp, Slot(remainder), Slot(zero));
        Jump(OpCodes.Jeq, target);
        var signs = TakeTemporary();
        Emit(OpCodes.Load, Slot(signs), Slot(remainder));
        Emit(OpCodes.Xor, Slot(signs), Slot(divisor));
        Emit(OpCodes.Cmp, Slot(signs), Slot(zero));
        Jump(OpCodes.Jge, target);
    }

    private void LoadAndForget(Expression expression)
    {
        var mark = m_slots.MarkTemporary();
        Load(expression);
        m_slots.ReleaseTemporary(mark);
    }

    private int Load(VMValue value)
    {
        var slot = TakeTemporary();
        Emit(OpCodes.Load, Slot(slot), m_parts.Constants.Get(value));
        return slot;
    }

    private int Copy(Variable variable)
    {
        var slot = TakeTemporary();
        Emit(OpCodes.Load, Slot(slot), Slot(SlotOf(variable)));
        return slot;
    }

    private int LoadConditional(Conditional conditional)
    {
        var result = TakeTemporary();
        var otherwise = NewLabel();
        var end = NewLabel();
        JumpIf(conditional.Condition, false, otherwise);
        Emit(OpCodes.Load, Slot(result), Slot(Load(conditional.WhenTrue, conditional.Kind!)));
        Jump(OpCodes.Jmp, end);
        Mark(otherwise);
        Emit(OpCodes.Load, Slot(result), Slot(Load(conditional.WhenFalse, conditional.Kind!)));
        Mark(end);
        return result;
    }

    private int LoadConversion(Conversion conversion)
    {
        var value = Load(conversion.Value);
        if (conversion.Value.Kind == conversion.Target)
        {
            CheckFilled(value, conversion.Value);
            return value;
        }

        if (conversion.Target == ValueKind.Integer)
        {
            Emit(OpCodes.FToI, Slot(value));
            return value;
        }

        ToFloat(value, conversion);
        return value;
    }

    // Moves the range so that it starts at 0, cuts off the higher bits, and moves it back.
    private int LoadWrap(Wrap wrap)
    {
        var half = m_parts.Constants.Get(VMValue.FromInteger(BigInteger.One << (wrap.Bits - 1)));
        var value = Load(wrap.Value);
        if (wrap.Kind == ValueKind.Float)
            return value;

        Emit(OpCodes.AddImm, Slot(value), half);
        Emit(OpCodes.And, Slot(value), Slot(Load(VMValue.FromInteger((BigInteger.One << wrap.Bits) - 1))));
        Emit(OpCodes.SubImm, Slot(value), half);
        return value;
    }

    private int LoadStep(Step step)
    {
        var isFloat = step.Variable.Kind == ValueKind.Float;
        var code = step.IsIncrement
            ? isFloat ? OpCodes.IncF : OpCodes.Inc
            : isFloat ? OpCodes.DecF : OpCodes.Dec;

        if (step.IsPrefix)
        {
            Emit(code, Slot(SlotOf(step.Variable)));
            return Copy(step.Variable);
        }

        var previous = Copy(step.Variable);
        Emit(code, Slot(SlotOf(step.Variable)));
        return previous;
    }

    private int LoadCall(Call call)
    {
        var arguments = call.Arguments.Select((argument, i) => Load(argument, call.Function.Parameters[i].Kind!)).ToArray();
        return EmitCall(m_parts.NameOf(call.Function), arguments);
    }

    private int LoadHookCall(HookCall call)
    {
        var arguments = call.Arguments.Select((argument, i) => call.Hook.Parameters[i] switch
        {
            VMValueKind.Array => EmitCall(m_parts.Library.Use(RuntimeLibrary.TO_ARRAY), Load(argument)),
            VMValueKind.Float => Load(argument, ValueKind.Float),
            _ => Load(argument)
        }).ToArray();

        EmitArguments(arguments);
        var result = TakeTemporary();
        m_code.EmitExec(result, m_parts.IndexOf(call.Hook));
        return call.Hook.Result is VMValueKind.Array ? LoadListOf(result) : result;
    }

    private int EmitCall(string chunk, params int[] arguments)
    {
        EmitArguments(arguments);
        var result = TakeTemporary();
        m_code.EmitCall(result, chunk);
        return result;
    }

    // All arguments are evaluated before the first "arg", because a call among them would take those that are waiting.
    private void EmitArguments(int[] arguments)
    {
        foreach (var argument in arguments)
            Emit(OpCodes.Arg, Slot(argument));
    }

    // See RuntimeLibrary for how a list is stored.
    private int LoadNewList(NewList list)
    {
        var elementKind = ((ListKind)list.Kind!).Element;
        var elements = TakeTemporary();
        Emit(OpCodes.ArrCreate, Slot(elements), Constant(list.Elements.Count));
        for (var i = 0; i < list.Elements.Count; i++)
        {
            // Released one by one, so that a long list does not need as many slots.
            var mark = m_slots.MarkTemporary();
            Emit(OpCodes.ArrSet, Slot(Load(list.Elements[i], elementKind!)), Slot(elements), Constant(i));
            m_slots.ReleaseTemporary(mark);
        }

        var result = LoadListOf(elements);
        if (list is { IsTable: true, Elements: [.., { MayBeNil: true }] })
            EmitCall(m_parts.Library.Use(RuntimeLibrary.TRIM), result);
        return result;
    }

    private int LoadListOf(int elements)
    {
        var length = TakeTemporary();
        Emit(OpCodes.ArrLen, Slot(length), Slot(elements));
        var lengthArray = TakeTemporary();
        Emit(OpCodes.ArrCreate, Slot(lengthArray), Constant(1));
        Emit(OpCodes.ArrSet, Slot(length), Slot(lengthArray), Constant(0));

        var list = TakeTemporary();
        Emit(OpCodes.ArrCreate, Slot(list), Constant(2));
        Emit(OpCodes.ArrSet, Slot(elements), Slot(list), Constant(0));
        Emit(OpCodes.ArrSet, Slot(lengthArray), Slot(list), Constant(1));
        return list;
    }

    private int LoadListLength(int list)
    {
        var length = TakeTemporary();
        Emit(OpCodes.ArrAccess, Slot(length), Slot(list), Constant(1));
        Emit(OpCodes.ArrAccess, Slot(length), Slot(length), Constant(0));
        return length;
    }

    private int LoadLength(Length length)
    {
        var value = Load(length.List);
        if (length.List.Kind is ListKind)
            return LoadListLength(value);

        Emit(OpCodes.StrLen, Slot(value), Slot(value));
        return value;
    }

    private int LoadElement(Element element)
    {
        var list = Load(element.List);
        var index = Load(element.Index);
        if (element is { IsTable: true, List.Kind: ListKind })
            return LoadTableElement(list, index);
        if (element.List.Kind is ListKind)
        {
            CheckIndex(list, index, element);
            Emit(OpCodes.ArrAccess, Slot(list), Slot(list), Constant(0));
            Emit(OpCodes.ArrAccess, Slot(list), Slot(list), Slot(index));
            return list;
        }

        var end = TakeTemporary();
        Emit(OpCodes.Load, Slot(end), Slot(index));
        Emit(OpCodes.Inc, Slot(end));
        Emit(OpCodes.StrSub, Slot(list), Slot(list), Slot(index), Slot(end));
        Jump(OpCodes.JErr, FailWith(ErrorCodes.VM2031_StringPositionOutOfRange, element));
        return list;
    }

    private int LoadTableElement(int list, int index)
    {
        var result = Load(VMValue.Undefined);
        var end = NewLabel();
        Emit(OpCodes.Cmp, Slot(index), Slot(LoadListLength(list)));
        Jump(OpCodes.Jge, end);
        Emit(OpCodes.Cmp, Slot(index), Slot(Load(VMValue.FromInteger(0))));
        Jump(OpCodes.Jls, end);
        Emit(OpCodes.ArrAccess, Slot(result), Slot(list), Constant(0));
        Emit(OpCodes.ArrAccess, Slot(result), Slot(result), Slot(index));
        Mark(end);
        return result;
    }

    private int LoadSetTableElement(SetElement change)
    {
        var list = Load(change.List);
        var index = Load(change.Index);
        var value = Load(change.Value, ((ListKind)change.List.Kind!).Element!);
        var length = LoadListLength(list);
        var zero = Load(VMValue.FromInteger(0));
        var nil = NewLabel();
        var add = NewLabel();
        var end = NewLabel();

        JumpIfNil(value, change.Value, nil);
        Emit(OpCodes.Cmp, Slot(index), Slot(length));
        Jump(OpCodes.Jeq, add);
        Emit(OpCodes.Cmp, Slot(index), Slot(length));
        Jump(OpCodes.Jgr, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, change));
        Emit(OpCodes.Cmp, Slot(index), Slot(zero));
        Jump(OpCodes.Jls, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, change));
        var elements = TakeTemporary();
        Emit(OpCodes.ArrAccess, Slot(elements), Slot(list), Constant(0));
        Emit(OpCodes.ArrSet, Slot(value), Slot(elements), Slot(index));
        Jump(OpCodes.Jmp, end);

        Mark(add);
        EmitCall(m_parts.Library.Use(RuntimeLibrary.APPEND), list, value);

        if (change.Value.MayBeNil)
        {
            Jump(OpCodes.Jmp, end);
            // Outside of the list there is nothing to remove.
            Mark(nil);
            Emit(OpCodes.Cmp, Slot(index), Slot(length));
            Jump(OpCodes.Jge, end);
            Emit(OpCodes.Cmp, Slot(index), Slot(zero));
            Jump(OpCodes.Jls, end);
            Emit(OpCodes.ArrAccess, Slot(elements), Slot(list), Constant(0));
            Emit(OpCodes.ArrSet, Slot(value), Slot(elements), Slot(index));
            EmitCall(m_parts.Library.Use(RuntimeLibrary.TRIM), list);
        }

        Mark(end);
        return value;
    }

    private int LoadInsertAt(InsertAt insert)
    {
        var list = Load(insert.List);
        var index = Load(insert.Index);
        var value = Load(insert.Value, ((ListKind)insert.List.Kind!).Element!);
        Emit(OpCodes.Cmp, Slot(index), Slot(LoadListLength(list)));
        Jump(OpCodes.Jgr, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, insert));
        Emit(OpCodes.Cmp, Slot(index), Slot(Load(VMValue.FromInteger(0))));
        Jump(OpCodes.Jls, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, insert));
        EmitCall(m_parts.Library.Use(RuntimeLibrary.APPEND), list, value);
        EmitCall(m_parts.Library.Use(RuntimeLibrary.MOVE_LAST), list, index);
        if (insert.Value.MayBeNil)
            EmitCall(m_parts.Library.Use(RuntimeLibrary.TRIM), list);
        return value;
    }

    private int LoadRemoveFromTable(RemoveAt remove)
    {
        var list = Load(remove.List);
        var index = Load(remove.Index);
        var result = Load(VMValue.Undefined);
        var length = LoadListLength(list);
        var zero = Load(VMValue.FromInteger(0));
        var end = NewLabel();
        var notEmpty = NewLabel();

        Emit(OpCodes.Cmp, Slot(index), Slot(length));
        Jump(OpCodes.Jeq, end);
        // Lua also accepts the length itself as position, and that is one less than the first one if the table is empty.
        Emit(OpCodes.Cmp, Slot(length), Slot(zero));
        Jump(OpCodes.Jnq, notEmpty);
        Emit(OpCodes.Cmp, Slot(index), Slot(Load(VMValue.FromInteger(-1))));
        Jump(OpCodes.Jeq, end);
        Mark(notEmpty);
        Emit(OpCodes.Cmp, Slot(index), Slot(length));
        Jump(OpCodes.Jgr, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, remove));
        Emit(OpCodes.Cmp, Slot(index), Slot(zero));
        Jump(OpCodes.Jls, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, remove));
        Emit(OpCodes.Load, Slot(result), Slot(EmitCall(m_parts.Library.Use(RuntimeLibrary.REMOVE), list, index)));
        EmitCall(m_parts.Library.Use(RuntimeLibrary.TRIM), list);
        Mark(end);
        return result;
    }

    private int LoadSetElement(SetElement change)
    {
        if (change.IsTable)
            return LoadSetTableElement(change);

        var list = Load(change.List);
        var index = Load(change.Index);
        var value = Load(change.Value, ((ListKind)change.List.Kind!).Element!);
        CheckIndex(list, index, change);
        Emit(OpCodes.ArrAccess, Slot(list), Slot(list), Constant(0));
        Emit(OpCodes.ArrSet, Slot(value), Slot(list), Slot(index));
        return value;
    }

    // The array has room for more elements than the list has. The VM itself refuses an index below 0.
    private void CheckIndex(int list, int index, Node node)
    {
        Emit(OpCodes.Cmp, Slot(index), Slot(LoadListLength(list)));
        Jump(OpCodes.Jge, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, node));
    }

    private int LoadAppend(Append append)
    {
        var list = Load(append.List);
        var value = Load(append.Value, ((ListKind)append.List.Kind!).Element!);
        return EmitCall(m_parts.Library.Use(RuntimeLibrary.APPEND), list, value);
    }

    private int LoadRemoveLast(RemoveLast remove)
    {
        var list = Load(remove.List);
        var lengthArray = TakeTemporary();
        Emit(OpCodes.ArrAccess, Slot(lengthArray), Slot(list), Constant(1));
        var last = TakeTemporary();
        Emit(OpCodes.ArrAccess, Slot(last), Slot(lengthArray), Constant(0));
        Emit(OpCodes.Dec, Slot(last));
        Emit(OpCodes.Cmp, Slot(last), Slot(Load(VMValue.FromInteger(0))));
        Jump(OpCodes.Jls, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, remove));
        Emit(OpCodes.ArrSet, Slot(last), Slot(lengthArray), Constant(0));

        Emit(OpCodes.ArrAccess, Slot(list), Slot(list), Constant(0));
        var result = TakeTemporary();
        Emit(OpCodes.ArrAccess, Slot(result), Slot(list), Slot(last));
        // So that the array does not hold it any longer.
        Emit(OpCodes.ArrSet, Slot(Load(VMValue.Undefined)), Slot(list), Slot(last));
        return result;
    }

    private int LoadRemoveAt(RemoveAt remove)
    {
        if (remove.IsTable)
            return LoadRemoveFromTable(remove);

        var list = Load(remove.List);
        var index = Load(remove.Index);
        CheckIndex(list, index, remove);
        Emit(OpCodes.Cmp, Slot(index), Slot(Load(VMValue.FromInteger(0))));
        Jump(OpCodes.Jls, FailWith(ErrorCodes.VM2030_ArrayIndexOutOfRange, remove));
        return EmitCall(m_parts.Library.Use(RuntimeLibrary.REMOVE), list, index);
    }

    private int LoadBoolean(Expression condition)
    {
        var result = Load(VMValue.FromInteger(0));
        var end = NewLabel();
        JumpIf(condition, false, end);
        Emit(OpCodes.Load, Slot(result), m_parts.Constants.Get(VMValue.FromInteger(1)));
        Mark(end);
        return result;
    }

    // The condition of a statement. Its temporary slots are free again for the statements after it.
    private void Test(Expression condition, bool jumpWhen, Label target)
    {
        JumpIf(condition, jumpWhen, target);
        ReleaseTemporary();
    }

    /// <summary>Jumps to <paramref name="target" /> when the condition is <paramref name="jumpWhen" />.</summary>
    private void JumpIf(Expression condition, bool jumpWhen, Label target)
    {
        Operators.EnsureStack(condition);
        switch (condition)
        {
            // "a or b" is true as soon as one side is; "a and b" is false as soon as one side is.
            case Logical logical when jumpWhen != logical.IsAnd:
                JumpIf(logical.Left, jumpWhen, target);
                JumpIf(logical.Right, jumpWhen, target);
                break;
            case Logical logical:
            {
                var skip = NewLabel();
                JumpIf(logical.Left, !jumpWhen, skip);
                JumpIf(logical.Right, jumpWhen, target);
                Mark(skip);
                break;
            }
            case Not not:
                JumpIf(not.Operand, !jumpWhen, target);
                break;
            case Comparison comparison:
                Compare(comparison, jumpWhen, target);
                break;
            case IsNil test:
            {
                var value = Load(test.Value);
                var isNil = NewLabel();
                JumpIfNil(value, test.Value, jumpWhen ? target : isNil);
                if (!jumpWhen)
                    Jump(OpCodes.Jmp, target);
                Mark(isNil);
                break;
            }
            case IsTruthy test:
            {
                var value = Load(test.Value);
                var isFalsy = NewLabel();
                JumpIfFalsy(value, test.Value, test.IsEmptyFalse, jumpWhen ? isFalsy : target);
                if (jumpWhen)
                    Jump(OpCodes.Jmp, target);
                Mark(isFalsy);
                break;
            }
            default:
            {
                var value = Load(condition);
                var zero = Load(condition.Kind == ValueKind.Float ? VMValue.FromFloat(0m) : VMValue.FromInteger(0));
                Emit(OpCodes.Cmp, Slot(value), Slot(zero));
                Jump(jumpWhen ? OpCodes.Jnq : OpCodes.Jeq, target);
                break;
            }
        }
    }

    private void Compare(Comparison comparison, bool jumpWhen, Label target)
    {
        var (whenTrue, whenFalse) = comparison.Operator switch
        {
            ComparisonOperator.Equal => (OpCodes.Jeq, OpCodes.Jnq),
            ComparisonOperator.NotEqual => (OpCodes.Jnq, OpCodes.Jeq),
            ComparisonOperator.Less => (OpCodes.Jls, OpCodes.Jge),
            ComparisonOperator.LessOrEqual => (OpCodes.Jle, OpCodes.Jgr),
            ComparisonOperator.Greater => (OpCodes.Jgr, OpCodes.Jle),
            _ => (OpCodes.Jge, OpCodes.Jls)
        };

        if (comparison.Operator is ComparisonOperator.Equal or ComparisonOperator.NotEqual && (comparison.Left.MayBeNil || comparison.Right.MayBeNil))
        {
            CompareWithNil(comparison, jumpWhen == comparison.Operator is ComparisonOperator.Equal, target);
            return;
        }

        // An integer becomes a float if the other side is one.
        var kind = comparison.Left.Kind == ValueKind.Float ? comparison.Left.Kind : comparison.Right.Kind!;
        var isLate = comparison.Left.MayBeNil && kind == ValueKind.Float && comparison.Left.Kind == ValueKind.Integer;
        var left = isLate ? Load(comparison.Left) : Load(comparison.Left, kind);
        var right = Load(comparison.Right, kind);
        if (isLate)
            ToFloat(left, comparison);
        Emit(kind == ValueKind.String ? OpCodes.StrCmp : OpCodes.Cmp, Slot(left), Slot(right));
        Jump(jumpWhen ? whenTrue : whenFalse, target);
    }

    /// <summary>Jumps if two values, of which one or both may be missing, are equal or not.</summary>
    private void CompareWithNil(Comparison comparison, bool jumpWhenEqual, Label target)
    {
        var left = Load(comparison.Left);
        var right = Load(comparison.Right);
        var end = NewLabel();
        var (whenEqual, whenDifferent) = jumpWhenEqual ? (target, end) : (end, target);

        var leftIsNil = NewLabel();
        JumpIfNil(left, comparison.Left, leftIsNil);
        JumpIfNil(right, comparison.Right, whenDifferent);
        var kind = comparison.Left.Kind!;
        if (kind != ValueKind.Nil && comparison.Right.Kind != ValueKind.Nil)
        {
            if (kind == ValueKind.Integer && comparison.Right.Kind == ValueKind.Float)
                ToFloat(left, comparison);
            else if (kind == ValueKind.Float && comparison.Right.Kind == ValueKind.Integer)
                ToFloat(right, comparison);
            Emit(kind == ValueKind.String ? OpCodes.StrCmp : OpCodes.Cmp, Slot(left), Slot(right));
            Jump(OpCodes.Jeq, whenEqual);
        }

        Jump(OpCodes.Jmp, whenDifferent);
        Mark(leftIsNil);
        JumpIfNil(right, comparison.Right, whenEqual);
        Jump(OpCodes.Jmp, whenDifferent);
        Mark(end);
    }

    private int SlotOf(Variable variable)
    {
        if (m_variables.TryGetValue(variable, out var slot))
            return slot;

        slot = TakeForVariable();
        m_variables.Add(variable, slot);
        if (variable.Name is not null)
            m_code.NameVariable(slot, variable.Name);
        return slot;
    }

    private void ReleaseTemporary() => m_slots.ReleaseTemporary(m_firstTemporary);

    private int TakeForVariable() => CheckSlot(m_slots.TakeForVariable());

    private int TakeTemporary() => CheckSlot(m_slots.TakeTemporary());

    private int CheckSlot(int slot) => slot <= m_highestSlot
        ? slot
        : throw new ScriptCompileException($"The script needs more than the {m_highestSlot + 1L} slots that are allowed.", m_location);

    private void Emit(OpCodes code, params ScriptInstructionArgument[] args) => m_code.Emit(code, args);

    private ScriptInstructionArgument Constant(int value) => m_parts.Constants.Get(VMValue.FromInteger(value));

    private static ScriptInstructionArgument Slot(int slot) => new(slot, InstructionArgumentType.MemoryAddress);

    private void Locate(Node node) => Locate(node.Location);

    private void Locate(CodeLocation location)
    {
        m_location = location;
        m_code.MarkSource(m_location.Line, m_location.Column);
    }

    private Label NewLabel()
    {
        var label = new Label();
        m_labels.Add(label);
        return label;
    }

    private void Mark(Label label) => label.Target = m_code.Count;

    private void Jump(OpCodes code, Label label)
    {
        label.References.Add((m_code.Count, code));
        Emit(code);
    }

    private Label FailWith(ErrorCodes code, Node node)
    {
        var label = NewLabel();
        m_failures.Add(new Failure(label, code, node.Location));
        return label;
    }

    private void WriteFailures()
    {
        if (m_failures.Count == 0)
            return;

        foreach (var (label, code, location) in m_failures)
        {
            m_code.MarkSource(location.Line, location.Column);
            Mark(label);
            Emit(OpCodes.Crash, Constant((int)code));
        }

        // Every chunk has to end with one.
        Emit(OpCodes.Ret);
    }

    private void PatchJumps()
    {
        foreach (var label in m_labels)
            foreach (var (index, code) in label.References)
                m_code.ReplaceAt(index,
                    new ScriptInstruction(code, [new ScriptInstructionArgument(label.Target, InstructionArgumentType.Label)]));
    }
}
