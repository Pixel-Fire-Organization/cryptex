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

    private readonly ScriptChunkComposer m_code;
    private readonly ConstantTable m_constants;
    private readonly int m_highestSlot;
    private readonly SlotAllocator m_slots = new();
    private readonly Dictionary<Variable, int> m_variables = [];
    private readonly Stack<LoopLabels> m_loops = new();
    private readonly List<Label> m_labels = [];
    private CodeLocation m_location;

    private CodeGenerator(string name, ConstantTable constants, int highestSlot)
    {
        m_code = new ScriptChunkComposer(name);
        m_constants = constants;
        m_highestSlot = highestSlot;
    }

    /// <exception cref="ScriptCompileException">The function needs too many slots.</exception>
    internal static ScriptChunk Generate(Function function, ConstantTable constants, int highestSlot)
    {
        var generator = new CodeGenerator(function.Name, constants, highestSlot);
        foreach (var statement in function.Body)
            generator.Write(statement);

        // Also what jumps past the last statement land on.
        generator.Emit(OpCodes.Ret);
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
                m_slots.ReleaseTemporary();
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
            case Break:
                Jump(OpCodes.Jmp, m_loops.Peek().Break);
                break;
            case Continue:
                Jump(OpCodes.Jmp, m_loops.Peek().Continue);
                break;
            case Print print:
                Emit(OpCodes.Print, Slot(Load(print.Value)));
                m_slots.ReleaseTemporary();
                break;
            case Exit exit:
                Emit(OpCodes.Exit, m_constants.Get(VMValue.FromInteger(exit.Code)));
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

    /// <summary>Evaluates into a temporary slot that nothing else uses, so an instruction may overwrite it.</summary>
    private int Load(Expression expression)
    {
        Operators.EnsureStack(expression);
        switch (expression)
        {
            case Constant constant:
                return Load(constant.Value);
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
                var left = Load(binary.Left, binary.Kind!);
                var right = Load(binary.Right, binary.Kind!);
                Emit(Operators.FindOpCode(binary.Operator, binary.Kind!)!.Value, Slot(left), Slot(right));
                return left;
            }
            case Assignment assignment:
            {
                var slot = Load(assignment.Value, assignment.Variable.Kind!);
                Emit(OpCodes.Load, Slot(SlotOf(assignment.Variable)), Slot(slot));
                return slot;
            }
            case Step step:
                return LoadStep(step);
            default:
                return LoadBoolean(expression);
        }
    }

    private int Load(Expression expression, ValueKind wanted)
        => wanted == ValueKind.Float && Operators.IsIntegerConstant(expression)
            ? Load(VMValue.FromFloat((decimal)((Constant)expression).Value.AsInteger()))
            : Load(expression);

    private int Load(VMValue value)
    {
        var slot = TakeTemporary();
        Emit(OpCodes.Load, Slot(slot), m_constants.Get(value));
        return slot;
    }

    private int Copy(Variable variable)
    {
        var slot = TakeTemporary();
        Emit(OpCodes.Load, Slot(slot), Slot(SlotOf(variable)));
        return slot;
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

    private int LoadBoolean(Expression condition)
    {
        var result = Load(VMValue.FromInteger(0));
        var end = NewLabel();
        JumpIf(condition, false, end);
        Emit(OpCodes.Load, Slot(result), m_constants.Get(VMValue.FromInteger(1)));
        Mark(end);
        return result;
    }

    // The condition of a statement. Its temporary slots are free again for the statements after it.
    private void Test(Expression condition, bool jumpWhen, Label target)
    {
        JumpIf(condition, jumpWhen, target);
        m_slots.ReleaseTemporary();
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

        // Only a constant can differ from the other side, and it becomes a float then.
        var kind = comparison.Left.Kind == ValueKind.Float ? comparison.Left.Kind : comparison.Right.Kind!;
        var left = Load(comparison.Left, kind);
        var right = Load(comparison.Right, kind);
        Emit(OpCodes.Cmp, Slot(left), Slot(right));
        Jump(jumpWhen ? whenTrue : whenFalse, target);
    }

    private int SlotOf(Variable variable)
    {
        if (m_variables.TryGetValue(variable, out var slot))
            return slot;

        slot = CheckSlot(m_slots.TakeForVariable());
        m_variables.Add(variable, slot);
        if (variable.Name is not null)
            m_code.NameVariable(slot, variable.Name);
        return slot;
    }

    private int TakeTemporary() => CheckSlot(m_slots.TakeTemporary());

    private int CheckSlot(int slot) => slot <= m_highestSlot
        ? slot
        : throw new ScriptCompileException($"The script needs more than the {m_highestSlot + 1L} slots that are allowed.", m_location);

    private void Emit(OpCodes code, params ScriptInstructionArgument[] args) => m_code.Emit(code, args);

    private static ScriptInstructionArgument Slot(int slot) => new(slot, InstructionArgumentType.MemoryAddress);

    private void Locate(Node node)
    {
        m_location = node.Location;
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

    private void PatchJumps()
    {
        foreach (var label in m_labels)
        foreach (var (index, code) in label.References)
            m_code.ReplaceAt(index,
                new ScriptInstruction(code, [new ScriptInstructionArgument(label.Target, InstructionArgumentType.Label)]));
    }
}
