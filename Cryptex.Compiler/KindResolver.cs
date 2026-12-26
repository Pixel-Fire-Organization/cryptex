using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace Cryptex.Compiler;

/// <summary>
///     Works out the kind of every variable and expression, and refuses a program where that is not possible. A
///     variable may be read further up than it gets its first value, and a parameter gets its kind from a call. So the
///     program is walked until nothing new is found. Only the last walk reports errors.
/// </summary>
internal sealed class KindResolver
{
    private bool m_hasChanged;
    private bool m_isLastWalk;
    private readonly bool m_mixesNumbers;
    private readonly List<Action> m_onlyNil = [];
    private Function m_function = null!;

    private KindResolver(bool mixesNumbers) => m_mixesNumbers = mixesNumbers;

    /// <exception cref="ScriptCompileException">A kind is unknown, or does not fit where it is used.</exception>
    internal static void Resolve(Program program)
    {
        var resolver = new KindResolver(program.MixesNumbers);
        do
        {
            resolver.m_hasChanged = false;
            resolver.m_onlyNil.Clear();
            resolver.Walk(program);
            // Only when nothing else is left to find, because every other kind is better than this one.
            if (!resolver.m_hasChanged)
                foreach (var decide in resolver.m_onlyNil)
                    decide();
        } while (resolver.m_hasChanged || resolver.m_onlyNil.Count > 0);

        resolver.m_isLastWalk = true;
        resolver.Walk(program);
    }

    private void Walk(Program program)
    {
        foreach (var function in program.Functions)
        {
            m_function = function;
            Walk(function.Body);
            if (function.HasResult && (function.HasReturnWithoutResult || Reachability.ReachesEnd(function.Body)))
                Report(function.Location, $"'{function.Name}' does not return a value on every path.");
        }
    }

    private void Walk(IReadOnlyList<Statement> statements)
    {
        foreach (var statement in statements)
            Walk(statement);
    }

    private void Walk(Statement? statement)
    {
        if (statement is null)
            return;

        Operators.EnsureStack(statement);
        switch (statement)
        {
            case Evaluate evaluate:
                ResolveEffect(evaluate.Expression);
                break;
            case Block block:
                Walk(block.Statements);
                break;
            case If branch:
                ResolveCondition(branch.Condition, false);
                Walk(branch.Then);
                Walk(branch.Otherwise);
                break;
            case Loop loop:
                // In the order of the source, so that the first error is reported.
                if (loop is { Condition: not null, ChecksFirst: true })
                    ResolveCondition(loop.Condition, false);
                Walk(loop.Body);
                Walk(loop.Update);
                if (loop is { Condition: not null, ChecksFirst: false })
                    ResolveCondition(loop.Condition, false);
                break;
            case ForEach loop:
                WalkForEach(loop);
                break;
            case Return result:
                WalkReturn(result);
                break;
            case Print print:
                if (Resolve(print.Value) is not { } kind)
                    break;
                if (kind == ValueKind.Boolean)
                    Report(print, "Printing a boolean is not supported; the VM would print 1 or 0.");
                else if (kind is ListKind)
                    Report(print, "Printing a list is not supported; print its elements.");
                break;
        }
    }

    private void WalkForEach(ForEach loop)
    {
        if (loop.List.Kind is ListKind { MayHoldNil: true } && !loop.Item.MayBeNil)
            m_hasChanged = loop.Item.MayBeNil = true;
        if (ResolveList(loop, loop.List)?.Element is { } element)
        {
            if (loop.Item.Kind is null)
            {
                loop.Item.Kind = element;
                m_hasChanged = true;
            }
            else if (!Join(loop.Item.Kind, element))
            {
                Report(loop, $"{Capital(loop.Item.Kind)} variable cannot take {Article(element)}.");
            }
        }

        Walk(loop.Body);
    }

    private void WalkReturn(Return result)
    {
        if (result.Value is null)
        {
            m_function.HasReturnWithoutResult = true;
            return;
        }

        m_function.HasResult = true;
        m_function.ResultKind = Fit(result, result.Value, Resolve(result.Value), m_function.ResultKind,
            (expected, kind) => $"'{m_function.Name}' returns {Article(expected)} elsewhere, but {Article(kind)} here.");
        if (result.Value.MayBeNil && !m_function.MayReturnNil)
            m_hasChanged = m_function.MayReturnNil = true;
    }

    // An expression whose value is not used, so a call needs no result.
    private void ResolveEffect(Expression expression)
    {
        switch (expression)
        {
            case Call call:
                ResolveArguments(call);
                break;
            case HookCall call:
                ResolveArguments(call);
                break;
            default:
                Resolve(expression);
                break;
        }
    }

    // Never null in the last walk, because everything unknown is an error there.
    private ValueKind? Resolve(Expression expression)
    {
        Operators.EnsureStack(expression);
        expression.Kind = ResolveKind(expression);
        expression.MayBeNil = MayBeNil(expression);
        return expression.Kind;
    }

    private static bool MayBeNil(Expression expression) => expression switch
    {
        Nil or Element { IsTable: true } or RemoveAt { IsTable: true } => true,
        Element element => MayHoldNil(element.List),
        RemoveAt remove => MayHoldNil(remove.List),
        RemoveLast remove => MayHoldNil(remove.List),
        VariableValue value => value.Variable.MayBeNil,
        Assignment assignment => assignment.Value.MayBeNil,
        SetElement change => change.Value.MayBeNil,
        InsertAt insert => insert.Value.MayBeNil,
        Call call => call.Function.MayReturnNil,
        Sequence sequence => sequence.Value.MayBeNil,
        Compound compound => compound.Value.MayBeNil,
        Conditional conditional => conditional.WhenTrue.MayBeNil || conditional.WhenFalse.MayBeNil,
        // "Or" only gives its left side if that is not nil.
        Choice choice => (choice.IsAnd && choice.Left.MayBeNil) || choice.Right.MayBeNil,
        _ => false
    };

    private static bool MayHoldNil(Expression list) => list.Kind is ListKind { MayHoldNil: true };

    private ValueKind? ResolveKind(Expression expression)
    {
        return expression switch
        {
            Constant constant => constant.ValueKind,
            Nil => ValueKind.Nil,
            VariableValue value => ResolveVariable(value),
            Unary unary => ResolveUnary(unary),
            Binary binary => ResolveBinary(binary),
            Assignment assignment => ResolveAssignment(assignment),
            Step step => ResolveStep(step),
            Sequence sequence => ResolveSequence(sequence),
            Compound compound => ResolveCompound(compound),
            Slice slice => ResolveSlice(slice),
            Call call => ResolveCall(call),
            HookCall call => ResolveCall(call),
            NewList list => ResolveNewList(list),
            Element element => ResolveElement(element),
            SetElement change => ResolveSetElement(change),
            Length length => ResolveLength(length),
            Append append => ResolveAppend(append),
            RemoveLast remove => ResolveList(remove, remove.List) is { } list ? list.Element ?? ReportUnknownElement(remove) : null,
            RemoveAt remove => ResolveRemoveAt(remove),
            CharacterCode code => ResolveCharacterCode(code),
            Conditional conditional => ResolveConditional(conditional),
            Conversion conversion => ResolveConversion(conversion),
            Floor floor => ResolveFloor(floor),
            Shift64 shift => ResolveShift(shift),
            Text text => ResolveText(text),
            TextPart part => ResolveTextPart(part),
            InsertAt insert => ResolveInsertAt(insert),
            Choice choice => ResolveChoice(choice),
            Wrap wrap => Resolve(wrap.Value) is { } kind && kind == ValueKind.Float ? kind : ResolveInteger(wrap.Value),
            RangeCheck check => ResolveInteger(check.Value),
            FilledList list => ResolveFilledList(list),
            Comparison or Not or IsTruthy or IsNil => ResolveCondition(expression, false),
            Logical => ResolveCondition(expression, true),
            _ => throw new ArgumentException($"{expression.GetType().Name} is unknown.")
        };
    }

    private ValueKind? ResolveVariable(VariableValue value)
    {
        var variable = value.Variable;
        if (variable is { Kind: null, MayBeNil: true })
            m_onlyNil.Add(() => variable.Kind = ValueKind.Nil);
        return variable.Kind ?? ReportUnknown(value, variable);
    }

    private ValueKind? ResolveAssignment(Assignment assignment)
    {
        var variable = assignment.Variable;
        variable.Kind = Fit(assignment, assignment.Value, Resolve(assignment.Value), variable.Kind,
            (expected, kind) => $"{Capital(expected)} variable cannot take {Article(kind)}.");
        Spread(assignment.Value, variable);
        return variable.Kind ?? (assignment.Value.Kind == ValueKind.Nil ? ValueKind.Nil : null);
    }

    private void Spread(Expression value, Variable variable)
    {
        if (value.MayBeNil && !variable.MayBeNil)
            m_hasChanged = variable.MayBeNil = true;
    }

    private ValueKind ResolveFloor(Floor floor)
    {
        if (Resolve(floor.Value) is { IsNumber: false } kind)
            Report(floor, $"This needs a number, not {Article(kind)}.");
        return ValueKind.Integer;
    }

    private ValueKind ResolveShift(Shift64 shift)
    {
        ResolveInteger(shift.Value);
        return ResolveInteger(shift.Count);
    }

    private ValueKind ResolveText(Text text)
    {
        if (Resolve(text.Value) is not { } kind)
            return ValueKind.String;
        if (kind is ListKind)
            Report(text, "A list has no text; use its elements.");
        else if (text.IsForJoining && !HasText(kind))
            Report(text, $"{Capital(kind)} cannot be joined to a text.");
        return ValueKind.String;
    }

    private ValueKind ResolveTextPart(TextPart part)
    {
        if (Resolve(part.Value) is { } kind && kind != ValueKind.String)
            Report(part, $"This needs a String, not {Article(kind)}.");
        ResolveIndex(part.First);
        ResolveIndex(part.Last);
        return ValueKind.String;
    }

    private ValueKind? ResolveCompound(Compound compound)
    {
        Walk(compound.Statements);
        return Resolve(compound.Value);
    }

    private ValueKind? ResolveSlice(Slice slice)
    {
        var kind = Resolve(slice.Value);
        foreach (var bound in new[] { slice.First, slice.Last })
            if (Resolve(bound) is { } found && found != ValueKind.Integer && found != ValueKind.Nil)
                Report(bound, $"A position must be an Integer, not {Article(found)}.");
        return kind is null or ListKind || kind == ValueKind.String ? kind : Report(slice, $"{Capital(kind)} has no elements.");
    }

    private ValueKind? ResolveInsertAt(InsertAt insert)
    {
        var list = ResolveList(insert, insert.List);
        ResolveIndex(insert.Index);
        return list is null ? Resolve(insert.Value) : FitElement(insert, list, insert.Value);
    }

    private ValueKind? ResolveChoice(Choice choice)
    {
        var left = choice.IsAnd ? Resolve(choice.Left) : ResolveTruthyValue(choice.Left);
        var right = Resolve(choice.Right);
        // The left side of "and" is only the value if it is nil or false, so its kind only counts if it is a boolean.
        if (choice is { IsAnd: true, IsEmptyFalse: false } && left is not null && left != ValueKind.Boolean)
            return right;
        if (left is null || right is null)
            return null;
        if (left == ValueKind.Nil)
            return right;

        return right == ValueKind.Nil || Join(left, right)
            ? left
            : Report(choice, $"The result needs one kind, but it can be {Article(left)} or {Article(right)}.");
    }

    // The kind that a value has if it is not nil or false. In "a and b or c", the kind of "a" does not matter.
    private ValueKind? ResolveTruthyValue(Expression value)
    {
        if (value is not Choice { IsAnd: true } choice)
            return Resolve(value);

        Operators.EnsureStack(value);
        Resolve(choice.Left);
        choice.Kind = ResolveTruthyValue(choice.Right);
        choice.MayBeNil = true;
        return choice.Kind;
    }

    private ValueKind? ResolveUnary(Unary unary)
    {
        if (Resolve(unary.Operand) is not { } kind)
            return null;

        var isSupported = unary.Operator is UnaryOperator.BitwiseNot ? kind == ValueKind.Integer : kind.IsNumber;
        return isSupported
            ? kind
            : Report(unary, $"'{unary.Symbol}' is not supported for {kind}.");
    }

    private ValueKind? ResolveBinary(Binary binary)
    {
        if (!TryResolveSides(binary, binary.Left, binary.Right, out var left, out var right))
            return null;
        if (binary.Operator is BinaryOperator.AddOrJoin && (left == ValueKind.String || right == ValueKind.String)
                                                        && HasText(left) && HasText(right))
            return ValueKind.String;
        if (binary.Operator is BinaryOperator.AddOrConcatenate && left == ValueKind.String && right == ValueKind.String)
            return ValueKind.String;
        if (binary.Operator is BinaryOperator.DivideToFloat && left.IsNumber && right.IsNumber)
            return ValueKind.Float;
        if (left == right && (Operators.FindOpCode(binary.Operator, left) is not null
                              || (left.IsNumber && binary.Operator is BinaryOperator.FloorDivide or BinaryOperator.FloorRemainder)))
            return left;

        return binary.Operator is BinaryOperator.Divide && left == ValueKind.Integer && right == ValueKind.Integer
            ? Report(binary, "Integer division is not supported because it would drop the remainder; write a float such as 10.0.")
            : Report(binary, $"'{binary.Symbol}' is not supported between {left} and {right}.");
    }

    private static bool HasText(ValueKind kind) => kind == ValueKind.String || kind.IsNumber;

    private ValueKind? ResolveStep(Step step)
    {
        if (step.Variable.Kind is not { } kind)
            return ReportUnknown(step, step.Variable);

        return kind.IsNumber ? kind : Report(step, $"'{step.Symbol}' needs a number.");
    }

    private ValueKind? ResolveSequence(Sequence sequence)
    {
        foreach (var effect in sequence.Effects)
            ResolveEffect(effect);
        return Resolve(sequence.Value);
    }

    private ValueKind? ResolveCall(Call call)
    {
        ResolveArguments(call);
        if (!call.Function.HasResult)
            return Report(call, $"'{call.Function.Name}' has no result.");

        var function = call.Function;
        if (function is { ResultKind: null, MayReturnNil: true })
            m_onlyNil.Add(() => function.ResultKind = ValueKind.Nil);
        return call.Function.ResultKind
               ?? Report(call, $"The kind of the result of '{call.Function.Name}' is not known, because it never returns a value of a known kind.");
    }

    private ValueKind? ResolveCall(HookCall call)
    {
        ResolveArguments(call);
        return call.Hook.Result switch
        {
            VMValueKind.Undefined => Report(call, $"The hook '{call.Hook.Name}' has no result."),
            // The signature does not tell the kind of the elements, so it comes from their use.
            VMValueKind.Array => call.Kind ?? new ListKind(),
            var result => KindOf(result)
        };
    }

    private void ResolveArguments(Call call)
    {
        var parameters = call.Function.Parameters;
        CheckCount(call, call.Function.Name, parameters.Count, call.Arguments.Count);

        for (var i = 0; i < Math.Min(parameters.Count, call.Arguments.Count); i++)
        {
            var parameter = parameters[i];
            parameter.Kind = Fit(call.Arguments[i], call.Arguments[i], Resolve(call.Arguments[i]), parameter.Kind,
                (expected, kind) => $"The parameter '{parameter.Name}' of '{call.Function.Name}' is {Article(expected)} elsewhere, but {Article(kind)} here.");
            Spread(call.Arguments[i], parameter);
        }
    }

    private void ResolveArguments(HookCall call)
    {
        var parameters = call.Hook.Parameters;
        CheckCount(call, call.Hook.Name, parameters.Count, call.Arguments.Count);

        for (var i = 0; i < Math.Min(parameters.Count, call.Arguments.Count); i++)
        {
            var argument = call.Arguments[i];
            if (parameters[i] is VMValueKind.Array)
            {
                // The application would see how lists are stored.
                if (ResolveList(argument, argument)?.Element is ListKind)
                    Report(argument, "A list of lists cannot be passed to a hook.");
                continue;
            }

            Fit(argument, argument, Resolve(argument), KindOf(parameters[i]), (expected, kind) => $"The hook {call.Hook} takes {Article(expected)} here, not {Article(kind)}.", true);
        }
    }

    private void CheckCount(Node call, string name, int expected, int count)
    {
        if (count != expected)
            Report(call, $"'{name}' takes {expected} argument{(expected == 1 ? "" : "s")}, not {count}.");
    }

    private static ValueKind KindOf(VMValueKind kind) => kind switch
    {
        VMValueKind.Integer => ValueKind.Integer,
        VMValueKind.Float => ValueKind.Float,
        _ => ValueKind.String
    };

    private ListKind ResolveNewList(NewList list)
    {
        // The same one in every walk, because others may already be joined with it.
        var kind = (ListKind?)list.Kind ?? new ListKind(list.ElementKind);
        list.Kind = kind;

        // Integer constants last, so that they become floats in a list such as "1, 2.5".
        foreach (var element in list.Elements)
            if (!Operators.IsIntegerConstant(element))
                FitElement(element, kind, element);
        foreach (var element in list.Elements)
            if (Operators.IsIntegerConstant(element))
                FitElement(element, kind, element);
        return kind;
    }

    private ListKind ResolveFilledList(FilledList list)
    {
        var kind = (ListKind?)list.Kind ?? new ListKind();
        list.Kind = kind;
        ResolveInteger(list.Count);
        FitElement(list, kind, list.Value);
        return kind;
    }

    private ValueKind? ResolveRemoveAt(RemoveAt remove)
    {
        var list = ResolveList(remove, remove.List);
        ResolveIndex(remove.Index);
        return list is null ? null : list.Element ?? ReportUnknownElement(remove);
    }

    private ValueKind? ResolveConditional(Conditional conditional)
    {
        ResolveCondition(conditional.Condition, false);
        if (!TryResolveSides(conditional, conditional.WhenTrue, conditional.WhenFalse, out var whenTrue, out var whenFalse))
            return null;
        if (whenTrue == ValueKind.Nil)
            return whenFalse;

        return whenFalse == ValueKind.Nil || Join(whenTrue, whenFalse)
            ? whenTrue
            : Report(conditional, $"Both values need the same kind, but one is {Article(whenTrue)} and the other {Article(whenFalse)}.");
    }

    private ValueKind? ResolveConversion(Conversion conversion)
    {
        if (Resolve(conversion.Value) is { } kind && !kind.IsNumber)
            return Report(conversion, $"{Capital(kind)} cannot be converted to {Article(conversion.Target)}.");
        return conversion.Target;
    }

    private ValueKind ResolveInteger(Expression value)
    {
        if (Resolve(value) is { } kind && kind != ValueKind.Integer)
            Report(value, $"This needs an Integer, not {Article(kind)}.");
        return ValueKind.Integer;
    }

    private ValueKind? ResolveElement(Element element)
    {
        var kind = Resolve(element.List);
        ResolveIndex(element.Index);
        return kind is ListKind list ? list.Element ?? ReportUnknownElement(element)
            : kind is null || (kind == ValueKind.String && !element.IsTable) ? kind
            : Report(element, $"{Capital(kind)} has no elements.");
    }

    private ValueKind? ResolveSetElement(SetElement change)
    {
        var kind = Resolve(change.List);
        ResolveIndex(change.Index);
        if (kind is ListKind list)
            return FitElement(change, list, change.Value);

        Resolve(change.Value);
        return kind is null ? null
            : Report(change, kind == ValueKind.String ? "The characters of a string cannot be changed." : $"{Capital(kind)} has no elements.");
    }

    private ValueKind ResolveLength(Length length)
    {
        if (Resolve(length.List) is { } kind and not ListKind && kind != ValueKind.String)
            Report(length, $"{Capital(kind)} has no length.");
        return ValueKind.Integer;
    }

    private ValueKind ResolveAppend(Append append)
    {
        if (ResolveList(append, append.List) is { } list)
            FitElement(append, list, append.Value);
        else
            Resolve(append.Value);
        return ValueKind.Integer;
    }

    private ValueKind ResolveCharacterCode(CharacterCode code)
    {
        if (Resolve(code.Text) is { } kind && kind != ValueKind.String)
            Report(code, $"{Capital(kind)} has no characters.");
        ResolveIndex(code.Index);
        return ValueKind.Integer;
    }

    private void ResolveIndex(Expression index)
    {
        if (Resolve(index) is { } kind && kind != ValueKind.Integer)
            Report(index, $"A position must be an Integer, not {Article(kind)}.");
    }

    private ListKind? ResolveList(Node node, Expression list)
    {
        if (Resolve(list) is not { } kind)
            return null;
        if (kind is not ListKind result)
            Report(node, $"This needs a List, not {Article(kind)}.");
        else
            return result;
        return null;
    }

    private ValueKind? FitElement(Node node, ListKind list, Expression value)
    {
        var found = Resolve(value);
        if (value.MayBeNil)
            list.AddNil(ref m_hasChanged);
        if (list.Element is not null)
            return Fit(node, value, found, list.Element, (expected, kind) => $"{Capital(kind)} cannot be in a List of {expected}.");

        if (found is not null && found != ValueKind.Nil && !list.TrySetElement(found, ref m_hasChanged))
            Report(node, "A list cannot contain itself.");
        return list.Element;
    }

    /// <summary>Checks a value that goes to a place which has one kind.</summary>
    /// <param name="node">What to report.</param>
    /// <param name="value">The value.</param>
    /// <param name="kind">Its kind, or <c>null</c> if it is not known yet.</param>
    /// <param name="expected">
    ///     The kind of the place, or <c>null</c> if the value decides it. Has to be read after the value is resolved,
    ///     which can find it, as in <c>f(f(1))</c>. A kind that was found must never be lost again.
    /// </param>
    /// <param name="describe">Makes the message from the expected and the actual kind.</param>
    /// <param name="takesAnyNumber">Whether an integer can become a float here in a language that mixes them.</param>
    /// <returns>The kind of the place.</returns>
    private ValueKind? Fit(Node node, Expression value, ValueKind? kind, ValueKind? expected, Func<ValueKind, ValueKind, string> describe,
        bool takesAnyNumber = false)
    {
        if (kind is null || kind == ValueKind.Nil)
            return expected;

        if (expected is null || expected == ValueKind.Nil)
        {
            m_hasChanged = true;
            return kind;
        }

        kind = Convert(node, value, kind, expected, takesAnyNumber);
        if (!Join(expected, kind))
            Report(node, describe(expected, kind) + (m_mixesNumbers && expected.IsNumber && kind.IsNumber
                ? " Integers and floats are different kinds; a whole number becomes a float with '.0' at its end."
                : ""));
        return expected;
    }

    private bool Join(ValueKind left, ValueKind right) => ListKind.TryJoin(left, right, ref m_hasChanged);

    /// <param name="condition">What is tested.</param>
    /// <param name="needsBoolean">Whether the value is used, so that a number cannot stand for true or false.</param>
    private ValueKind ResolveCondition(Expression condition, bool needsBoolean)
    {
        Operators.EnsureStack(condition);
        condition.Kind = ValueKind.Boolean;
        switch (condition)
        {
            case Logical logical:
                ResolveCondition(logical.Left, needsBoolean);
                ResolveCondition(logical.Right, needsBoolean);
                break;
            case Not not:
                ResolveCondition(not.Operand, false);
                break;
            case Comparison comparison:
                if (TryResolveSides(comparison, comparison.Left, comparison.Right, out var left, out var right)
                    && !(left == right && CanCompare(comparison.Operator, left)) && !IsTestForNil(comparison.Operator, left, right))
                    Report(comparison, $"'{comparison.Symbol}' is not supported between {left} and {right}.");
                break;
            case IsTruthy test:
                Resolve(test.Value);
                break;
            case IsNil test:
                Resolve(test.Value);
                break;
            default:
                if (Resolve(condition) is { } kind && kind != ValueKind.Boolean && (needsBoolean || !kind.IsNumber))
                    Report(condition, $"{Capital(kind)} cannot be used as a condition here.");
                break;
        }

        return ValueKind.Boolean;
    }

    private static bool CanCompare(ComparisonOperator op, ValueKind kind)
        => kind.IsNumber || kind == ValueKind.String
                         || (kind == ValueKind.Boolean && op is ComparisonOperator.Equal or ComparisonOperator.NotEqual);

    private static bool IsTestForNil(ComparisonOperator op, ValueKind left, ValueKind right)
        => op is ComparisonOperator.Equal or ComparisonOperator.NotEqual && (left == ValueKind.Nil || right == ValueKind.Nil);

    private bool TryResolveSides(Node node, Expression left, Expression right, [NotNullWhen(true)] out ValueKind? leftKind,
        [NotNullWhen(true)] out ValueKind? rightKind)
    {
        leftKind = Resolve(left);
        rightKind = Resolve(right);
        if (leftKind is null || rightKind is null)
            return false;

        leftKind = Convert(node, left, leftKind, rightKind, node is not Conditional);
        rightKind = Convert(node, right, rightKind, leftKind, node is not Conditional);
        return true;
    }

    /// <returns>The kind that the expression has where <paramref name="wanted" /> is needed.</returns>
    private ValueKind Convert(Node node, Expression expression, ValueKind kind, ValueKind wanted, bool canMix)
    {
        if (wanted != ValueKind.Float || (m_mixesNumbers && !canMix))
            return kind;
        if (!Operators.IsIntegerConstant(expression))
            return m_mixesNumbers && kind == ValueKind.Integer ? wanted : kind;

        var integer = ((Constant)expression).Value.AsInteger();
        if (BigInteger.Abs(integer) > (BigInteger)decimal.MaxValue)
            Report(node, $"The number {integer} is out of range for a decimal.");
        return ValueKind.Float;
    }

    private static string Article(ValueKind kind) => (kind == ValueKind.Integer ? "an " : "a ") + kind;

    private static string Capital(ValueKind kind) => (kind == ValueKind.Integer ? "An " : "A ") + kind;

    private ValueKind? ReportUnknown(Node node, Variable variable)
        => Report(node, $"The kind of '{variable.Name}' is not known, because it never gets a value of a known kind.");

    private ValueKind? ReportUnknownElement(Node node)
        => Report(node, "The kind of the elements is not known, because the list never gets one of a known kind.");

    private ValueKind? Report(Node node, string message) => Report(node.Location, message);

    private ValueKind? Report(CodeLocation location, string message)
        => m_isLastWalk ? throw new ScriptCompileException(message, location) : null;
}
