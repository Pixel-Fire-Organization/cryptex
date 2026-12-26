using System.Numerics;
using Cryptex.Compiler;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CSharpTranspiler.Compilation;

// The expressions.
internal sealed partial class MethodBinder
{
    /// <summary>Reads an expression that stands alone as a statement.</summary>
    private Expression BindEffect(ExpressionSyntax effect) => effect switch
    {
        AssignmentExpressionSyntax or ObjectCreationExpressionSyntax => BindValue(effect).Node,
        InvocationExpressionSyntax call => BindCall(call).Node,
        PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression or (int)SyntaxKind.PostDecrementExpression } step
            => BindStep(step, step.Operand, step.IsKind(SyntaxKind.PostIncrementExpression), true).Node,
        PrefixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PreIncrementExpression or (int)SyntaxKind.PreDecrementExpression } => BindValue(effect).Node,
        _ => throw Errors.At(effect, "Only an assignment, a call or a step such as 'i++' can be a statement.")
    };

    /// <summary>Reads an expression for a place that has a type.</summary>
    private Value BindTo(ExpressionSyntax expression, CSharpType target)
    {
        Errors.EnsureStack(expression);
        var location = Errors.LocationOf(expression);
        switch (expression)
        {
            case ParenthesizedExpressionSyntax { Expression: var inner }:
                return BindTo(inner, target);
            case CollectionExpressionSyntax collection when target is ListType list:
                return NewList(location, list, collection.Elements.Select(element => element is ExpressionElementSyntax { Expression: var value }
                    ? value
                    : throw Errors.At(element, "'..' is not supported.")));
            case InitializerExpressionSyntax initializer when target is ListType { IsArray: true } array:
                return NewList(location, array, initializer.Expressions);
            case ImplicitObjectCreationExpressionSyntax creation when target is ListType { IsArray: false } list:
                return BindNewList(location, list, creation.ArgumentList, creation.Initializer);
            case ConditionalExpressionSyntax conditional:
            {
                var condition = BindCondition(conditional.Condition);
                if (IsTyped(conditional.WhenTrue) && IsTyped(conditional.WhenFalse))
                    return Conversions.Convert(Choose(conditional, condition, BindValue(conditional.WhenTrue), BindValue(conditional.WhenFalse), target), target);
                return Choose(location, condition, BindTo(conditional.WhenTrue, target), BindTo(conditional.WhenFalse, target));
            }
            default:
                return Conversions.Convert(BindValue(expression), target);
        }
    }

    // The others get their type from the place where they are used.
    private static bool IsTyped(ExpressionSyntax expression) => expression switch
    {
        ParenthesizedExpressionSyntax { Expression: var inner } => IsTyped(inner),
        ConditionalExpressionSyntax conditional => IsTyped(conditional.WhenTrue) && IsTyped(conditional.WhenFalse),
        CollectionExpressionSyntax or ImplicitObjectCreationExpressionSyntax => false,
        _ => true
    };

    private Value BindValue(ExpressionSyntax expression)
    {
        Errors.EnsureStack(expression);
        var location = Errors.LocationOf(expression);
        switch (expression)
        {
            case ParenthesizedExpressionSyntax { Expression: var inner }:
                return BindValue(inner);
            case LiteralExpressionSyntax literal:
                return BindLiteral(literal);
            case InterpolatedStringExpressionSyntax text:
                return BindInterpolation(text);
            case IdentifierNameSyntax name:
                return BindName(name);
            case BinaryExpressionSyntax binary:
                return BindBinary(binary);
            case PrefixUnaryExpressionSyntax unary:
                return BindPrefix(unary);
            case PostfixUnaryExpressionSyntax { RawKind: (int)SyntaxKind.PostIncrementExpression or (int)SyntaxKind.PostDecrementExpression } step:
                return BindStep(step, step.Operand, step.IsKind(SyntaxKind.PostIncrementExpression), false);
            case AssignmentExpressionSyntax assignment:
                return BindAssignment(assignment);
            case CastExpressionSyntax cast:
            {
                var target = m_types.Read(cast.Type);
                var value = BindTyped(cast.Expression, target);
                return Conversions.TryCast(value, target) is { } converted
                    ? converted
                    : throw Errors.At(cast, target == CSharpType.Char && value.Type != CSharpType.String && value.Type is SimpleType or NumberType
                        ? "Only a constant can be converted to 'char'; the VM cannot make a character from a number."
                        : $"'{value.Type}' cannot be converted to '{target}'.");
            }
            case ConditionalExpressionSyntax conditional:
            {
                var condition = BindCondition(conditional.Condition);
                return Choose(conditional, condition, BindValue(conditional.WhenTrue), BindValue(conditional.WhenFalse), null);
            }
            case ArrayCreationExpressionSyntax array:
                return BindNewArray(array);
            case ImplicitArrayCreationExpressionSyntax { Commas.Count: 0 } array:
                return BindNewArray(array);
            case ObjectCreationExpressionSyntax creation when m_types.Read(creation.Type) is ListType { IsArray: false } list:
                return BindNewList(location, list, creation.ArgumentList, creation.Initializer);
            case ElementAccessExpressionSyntax access:
            {
                var (list, index, element) = BindElement(access);
                return new Value(new Element(location, list.Node, index.Node), element);
            }
            case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression } member:
                return BindMember(member);
            case InvocationExpressionSyntax call:
            {
                var result = BindCall(call);
                return result.Type == CSharpType.Void ? throw Errors.At(call, "This call has no result.") : result;
            }
            case CollectionExpressionSyntax or ImplicitObjectCreationExpressionSyntax:
                throw Errors.At(expression, "The type of this is not known here; write it in front of the variable, or 'new' with a type.");
            default:
                throw Errors.NotSupported(expression);
        }
    }

    private Value BindTyped(ExpressionSyntax expression, CSharpType target) => IsTyped(expression) ? BindValue(expression) : BindTo(expression, target);

    private static Value BindLiteral(LiteralExpressionSyntax literal)
    {
        var location = Errors.LocationOf(literal);
        return literal.Token.Value switch
        {
            int value => Value.Of(location, value, CSharpType.Int),
            uint value => Value.Of(location, value, CSharpType.UInt),
            long value => Value.Of(location, value, CSharpType.Long),
            ulong value => Value.Of(location, value, CSharpType.ULong),
            decimal value => Value.Of(location, VMValue.FromFloat(value), CSharpType.Decimal),
            char value => Value.Of(location, VMValue.FromString(value.ToString()), CSharpType.Char),
            string value when literal.IsKind(SyntaxKind.StringLiteralExpression) => Value.Of(location, value),
            bool value => Value.Of(location, value),
            float or double => throw Errors.At(literal, "The types 'float' and 'double' are not supported; write a decimal with 'm' at its end, such as 1.5m."),
            _ => throw Errors.NotSupported(literal)
        };
    }

    private Value BindInterpolation(InterpolatedStringExpressionSyntax text)
    {
        var location = Errors.LocationOf(text);
        var result = Value.Of(location, "");
        // The parser leaves "{{" as it is, which means one brace, except in a raw string.
        var isRaw = !text.StringStartToken.IsKind(SyntaxKind.InterpolatedStringStartToken) && !text.StringStartToken.IsKind(SyntaxKind.InterpolatedVerbatimStringStartToken);
        foreach (var content in text.Contents)
            switch (content)
            {
                case InterpolatedStringTextSyntax part:
                    var characters = part.TextToken.ValueText;
                    result = Operators.Join(location, "$", result, Value.Of(Errors.LocationOf(part),
                        isRaw ? characters : characters.Replace("{{", "{").Replace("}}", "}")));
                    break;
                case InterpolationSyntax { AlignmentClause: null, FormatClause: null } hole:
                    result = Operators.Join(Errors.LocationOf(hole), "$", result, BindValue(hole.Expression));
                    break;
                default:
                    throw Errors.At(content, "A width or format in an interpolated string is not supported.");
            }

        return result;
    }

    private Value BindName(IdentifierNameSyntax name)
    {
        var local = Lookup(name);
        var location = Errors.LocationOf(name);
        return local.Constant is { } constant
            ? Value.Of(location, constant.Constant!.Value, constant.Type)
            : new Value(new VariableValue(location, local.Variable!), local.Type!);
    }

    private Local Lookup(IdentifierNameSyntax name)
    {
        var text = name.Identifier.ValueText;
        if (m_scopes.Find(text) is not { } local || (m_methods.ContainsKey(text) && !local.IsDeclared))
            throw Errors.At(name, m_methods.ContainsKey(text)
                ? $"'{text}' is a method, which cannot be used as a value."
                : $"There is no variable '{text}'.");
        if (m_scopes.IsOuter(local) && local.Constant is null)
            throw Errors.At(name, $"'{text}' is declared outside of the function. Only a 'const' can be used there; pass others as an argument.");
        return local.IsDeclared ? local : throw Errors.At(name, $"'{text}' is declared further down.");
    }

    private Local LookupForChange(IdentifierNameSyntax name)
    {
        var local = Lookup(name);
        return local.Protection is null ? local : throw Errors.At(name, $"'{local.Name}' {local.Protection} and cannot be changed.");
    }

    private Value BindBinary(BinaryExpressionSyntax binary)
    {
        var left = BindValue(binary.Left);
        if (binary.Kind() is SyntaxKind.CoalesceExpression or SyntaxKind.IsExpression or SyntaxKind.AsExpression or SyntaxKind.UnsignedRightShiftExpression)
            throw Errors.At(binary, $"'{binary.OperatorToken.ValueText}' is not supported.");

        var right = BindValue(binary.Right);
        var location = Errors.LocationOf(binary);
        var symbol = binary.OperatorToken.ValueText;
        return binary.Kind() switch
        {
            SyntaxKind.LogicalAndExpression => Operators.Combine(location, true, left, right),
            SyntaxKind.LogicalOrExpression => Operators.Combine(location, false, left, right),
            SyntaxKind.EqualsExpression => Operators.Compare(location, ComparisonOperator.Equal, symbol, left, right),
            SyntaxKind.NotEqualsExpression => Operators.Compare(location, ComparisonOperator.NotEqual, symbol, left, right),
            SyntaxKind.LessThanExpression => Operators.Compare(location, ComparisonOperator.Less, symbol, left, right),
            SyntaxKind.LessThanOrEqualExpression => Operators.Compare(location, ComparisonOperator.LessOrEqual, symbol, left, right),
            SyntaxKind.GreaterThanExpression => Operators.Compare(location, ComparisonOperator.Greater, symbol, left, right),
            SyntaxKind.GreaterThanOrEqualExpression => Operators.Compare(location, ComparisonOperator.GreaterOrEqual, symbol, left, right),
            _ => Operators.Calculate(location, OperatorOf(binary, binary.OperatorToken), symbol, left, right)
        };
    }

    /// <summary>The operator of a calculation, also for its form with an assignment.</summary>
    private static BinaryOperator OperatorOf(SyntaxNode node, SyntaxToken token) => token.ValueText.TrimEnd('=') switch
    {
        "+" => BinaryOperator.AddOrJoin,
        "-" => BinaryOperator.Subtract,
        "*" => BinaryOperator.Multiply,
        "/" => BinaryOperator.Divide,
        "%" => BinaryOperator.Remainder,
        "&" => BinaryOperator.And,
        "|" => BinaryOperator.Or,
        "^" => BinaryOperator.Xor,
        "<<" => BinaryOperator.ShiftLeft,
        ">>" => BinaryOperator.ShiftRight,
        _ => throw Errors.At(node, $"'{token.ValueText}' is not supported.")
    };

    private Value BindPrefix(PrefixUnaryExpressionSyntax unary)
    {
        var location = Errors.LocationOf(unary);
        switch (unary.Kind())
        {
            case SyntaxKind.UnaryPlusExpression:
                return Operators.Promote(location, "+", BindValue(unary.Operand));
            case SyntaxKind.UnaryMinusExpression:
                return Operators.Negate(location, BindValue(unary.Operand), unary.Operand is LiteralExpressionSyntax);
            case SyntaxKind.BitwiseNotExpression:
                return Operators.Complement(location, BindValue(unary.Operand));
            case SyntaxKind.LogicalNotExpression:
                return Operators.Not(location, BindValue(unary.Operand));
            case SyntaxKind.PreIncrementExpression or SyntaxKind.PreDecrementExpression:
                return BindStep(unary, unary.Operand, unary.IsKind(SyntaxKind.PreIncrementExpression), true);
            default:
                throw Errors.At(unary, $"'{unary.OperatorToken.ValueText}' is not supported.");
        }
    }

    /// <param name="node">The whole expression.</param>
    /// <param name="operand">What is changed.</param>
    /// <param name="isIncrement">Whether 1 is added or subtracted.</param>
    /// <param name="hasNewValue">Whether the value of the expression is the new one, or not used.</param>
    private Value BindStep(ExpressionSyntax node, ExpressionSyntax operand, bool isIncrement, bool hasNewValue)
    {
        var (op, symbol) = isIncrement ? (BinaryOperator.AddOrJoin, "++") : (BinaryOperator.Subtract, "--");
        return Change(node, operand, hasNewValue, old =>
        {
            if (!old.Type.IsWhole && old.Type != CSharpType.Decimal)
                throw Operators.NotSupported(Errors.LocationOf(node), symbol, old);
            return Operators.Calculate(old.Location, op, symbol, old, Value.Of(old.Location, 1, CSharpType.Int));
        });
    }

    private Value BindAssignment(AssignmentExpressionSyntax assignment)
    {
        var location = Errors.LocationOf(assignment);
        if (!assignment.IsKind(SyntaxKind.SimpleAssignmentExpression))
            return Change(assignment, assignment.Left, true, old => Combine(assignment, old));

        switch (WithoutParentheses(assignment.Left))
        {
            case IdentifierNameSyntax name:
            {
                var local = LookupForChange(name);
                return new Value(new Assignment(location, local.Variable!, BindTo(assignment.Right, local.Type!).Node), local.Type!);
            }
            case ElementAccessExpressionSyntax access:
            {
                var (list, index, element) = BindElement(access);
                CheckCanSetElement(access, list);
                return new Value(new SetElement(location, list.Node, index.Node, BindTo(assignment.Right, element).Node), element);
            }
            default:
                throw CannotAssign(assignment.Left);
        }
    }

    /// <summary>The new value for "x += y" and the others.</summary>
    private Value Combine(AssignmentExpressionSyntax assignment, Value old)
    {
        var location = Errors.LocationOf(assignment);
        var op = OperatorOf(assignment, assignment.OperatorToken);
        var right = BindValue(assignment.Right);
        var result = Operators.Calculate(location, op, assignment.OperatorToken.ValueText, old, right);
        if (Conversions.TryConvert(result, old.Type) is { } converted)
            return converted;

        // C# puts a cast here, but only if the right side alone would not need one.
        return (op is BinaryOperator.ShiftLeft or BinaryOperator.ShiftRight || Conversions.TryConvert(right, old.Type) is not null)
               && Conversions.TryCast(result, old.Type) is { } cast
            ? cast
            : throw new ScriptCompileException($"'{result.Type}' cannot be converted to '{old.Type}'.", location);
    }

    /// <summary>Gives a variable or element a value that depends on its old one. The list and index are evaluated only once.</summary>
    private Value Change(ExpressionSyntax node, ExpressionSyntax target, bool hasNewValue, Func<Value, Value> change)
    {
        var location = Errors.LocationOf(node);
        List<Expression> effects = [];
        Func<Value, Expression> store;
        Value current;
        switch (WithoutParentheses(target))
        {
            case IdentifierNameSyntax name:
            {
                var local = LookupForChange(name);
                current = new Value(new VariableValue(location, local.Variable!), local.Type!);
                store = value => new Assignment(location, local.Variable!, value.Node);
                break;
            }
            case ElementAccessExpressionSyntax access:
            {
                var (list, index, element) = BindElement(access);
                CheckCanSetElement(access, list);
                var hiddenList = Keep(list);
                var hiddenIndex = Keep(index);
                current = Keep(new Value(new Element(location, hiddenList.Node, hiddenIndex.Node), element));
                // Read again, because an expression can only be used at one place.
                store = value => new SetElement(location, new VariableValue(location, ((VariableValue)hiddenList.Node).Variable),
                    new VariableValue(location, ((VariableValue)hiddenIndex.Node).Variable), value.Node);
                break;
            }
            default:
                throw CannotAssign(target);
        }

        if (hasNewValue)
        {
            var type = current.Type;
            var changed = store(change(current));
            return new Value(effects.Count == 0 ? changed : new Sequence(location, effects, changed), type);
        }

        var old = Keep(current);
        effects.Add(store(change(old)));
        return new Value(new Sequence(location, effects, new VariableValue(location, ((VariableValue)old.Node).Variable)), old.Type);

        Value Keep(Value value)
        {
            var hidden = new Variable(null, value.Type.Kind);
            effects.Add(new Assignment(location, hidden, value.Node));
            return new Value(new VariableValue(location, hidden), value.Type);
        }
    }

    private static ExpressionSyntax WithoutParentheses(ExpressionSyntax expression)
    {
        while (expression is ParenthesizedExpressionSyntax { Expression: var inner })
            expression = inner;
        return expression;
    }

    private static ScriptCompileException CannotAssign(ExpressionSyntax target) => Errors.At(target, "Only variables and elements can be assigned.");

    private static void CheckCanSetElement(ElementAccessExpressionSyntax access, Value list)
    {
        if (list.Type is not ListType)
            throw Errors.At(access, "The characters of a string cannot be changed.");
    }

    private (Value List, Value Index, CSharpType Element) BindElement(ElementAccessExpressionSyntax access)
    {
        var list = BindValue(access.Expression);
        var element = list.Type is ListType type ? type.Element
            : list.Type == CSharpType.String ? CSharpType.Char
            : throw Errors.At(access, $"'{list.Type}' has no elements.");
        if (access.ArgumentList.Arguments.Count != 1)
            throw Errors.At(access, "Only one index is supported.");

        var index = BindArgument(access.ArgumentList.Arguments[0]);
        // Only an array takes a "long".
        var converted = Conversions.TryConvert(index, CSharpType.Int) ?? (list.Type is ListType { IsArray: true } ? Conversions.TryConvert(index, CSharpType.Long) : null);
        return (list, converted ?? throw Errors.At(access.ArgumentList, $"An index must be an 'int', not '{index.Type}'."), element);
    }

    private Value Choose(ConditionalExpressionSyntax conditional, Value condition, Value whenTrue, Value whenFalse, CSharpType? target)
    {
        var type = whenTrue.Type == whenFalse.Type ? whenTrue.Type
            : Conversions.TryConvert(whenFalse, whenTrue.Type) is not null ? whenTrue.Type
            : Conversions.TryConvert(whenTrue, whenFalse.Type) is not null ? whenFalse.Type
            : target ?? throw Errors.At(conditional, $"Both values need the same type, but one is '{whenTrue.Type}' and the other '{whenFalse.Type}'.");
        return Choose(Errors.LocationOf(conditional), condition, Conversions.Convert(whenTrue, type), Conversions.Convert(whenFalse, type));
    }

    private static Value Choose(CodeLocation location, Value condition, Value whenTrue, Value whenFalse)
    {
        if (condition.Constant is { } constant && whenTrue.IsConstant && whenFalse.IsConstant)
            return Operators.IsTrue(constant) ? whenTrue : whenFalse;
        return new Value(new Conditional(location, condition.Node, whenTrue.Node, whenFalse.Node), whenTrue.Type);
    }

    private Value NewList(CodeLocation location, ListType type, IEnumerable<ExpressionSyntax> elements)
        => new(new NewList(location, [.. elements.Select(element => BindTo(element, type.Element).Node)]) { ElementKind = type.Element.Kind }, type);

    private Value BindNewList(CodeLocation location, ListType type, ArgumentListSyntax? arguments, InitializerExpressionSyntax? initializer)
    {
        if (arguments?.Arguments.Count > 0)
            throw Errors.At(arguments, "A new list cannot have arguments.");
        if (initializer is not null && !initializer.IsKind(SyntaxKind.CollectionInitializerExpression) && initializer.Expressions.Count > 0)
            throw Errors.NotSupported(initializer);
        return NewList(location, type, (IEnumerable<ExpressionSyntax>?)initializer?.Expressions ?? []);
    }

    private Value BindNewArray(ArrayCreationExpressionSyntax creation)
    {
        var location = Errors.LocationOf(creation);
        var sizes = creation.Type.RankSpecifiers[0];
        if (sizes.Rank != 1)
            throw Errors.At(sizes, "Only arrays with one dimension are supported.");
        var type = (ListType)m_types.Read(creation.Type);
        if (creation.Initializer is not null)
            return sizes.Sizes[0] is OmittedArraySizeExpressionSyntax
                ? NewList(location, type, creation.Initializer.Expressions)
                : throw Errors.At(sizes, "An array with elements cannot have a length as well.");

        var count = BindValue(sizes.Sizes[0]);
        var length = Conversions.TryConvert(count, CSharpType.Int) ?? Conversions.TryConvert(count, CSharpType.Long)
            ?? throw Errors.At(sizes, $"A length must be an 'int', not '{count.Type}'.");
        if (length.Constant is { } constant && constant.AsInteger().Sign < 0)
            throw Errors.At(sizes, "The length of an array cannot be negative.");

        var element = type.Element;
        var value = element == CSharpType.Bool || element.IsWhole ? Value.Of(location, BigInteger.Zero, element)
            : element == CSharpType.Decimal ? Value.Of(location, VMValue.FromFloat(0m), element)
            : element == CSharpType.Char ? Value.Of(location, VMValue.FromString("\0"), element)
            : throw Errors.At(creation, $"The elements of a new '{type}' would be 'null', which is not supported; list them.");
        return new Value(new FilledList(location, length.Node, value.Node), type);
    }

    private Value BindNewArray(ImplicitArrayCreationExpressionSyntax creation)
    {
        var values = creation.Initializer.Expressions.Select(BindValue).ToList();
        // The type that all others can become.
        var type = values.Select(value => value.Type).FirstOrDefault(type => values.TrueForAll(value => Conversions.TryConvert(value, type) is not null))
                   ?? throw Errors.At(creation, "The elements have no common type.");
        if (type == CSharpType.UInt || type == CSharpType.ULong)
            throw Errors.At(creation, $"The type '{type}' is not supported.");
        return new Value(new NewList(Errors.LocationOf(creation), [.. values.Select(value => Conversions.Convert(value, type).Node)]) { ElementKind = type.Kind },
            new ListType(type, true));
    }

    private Value BindMember(MemberAccessExpressionSyntax member)
    {
        var location = Errors.LocationOf(member);
        var name = member.Name.Identifier.ValueText;
        switch (member.Expression)
        {
            case PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.StringKeyword } when name == "Empty":
                return Value.Of(location, "") with { Constant = null };
            case PredefinedTypeSyntax predefined:
                return (m_types.Read(predefined), name) switch
                {
                    (NumberType type, "MaxValue") => Value.Of(location, type.Highest, type),
                    (NumberType type, "MinValue") => Value.Of(location, type.Lowest, type),
                    (SimpleType type, "MaxValue") when type == CSharpType.Decimal => Value.Of(location, VMValue.FromFloat(decimal.MaxValue), type),
                    (SimpleType type, "MinValue") when type == CSharpType.Decimal => Value.Of(location, VMValue.FromFloat(decimal.MinValue), type),
                    _ => throw UnknownMember()
                };
            case IdentifierNameSyntax { Identifier.ValueText: "BigInteger" } type when m_scopes.Find("BigInteger") is null:
                m_types.Read(type);
                return new Value(Value.Of(location, name switch
                {
                    "Zero" => BigInteger.Zero,
                    "One" => BigInteger.One,
                    "MinusOne" => BigInteger.MinusOne,
                    _ => throw UnknownMember()
                }, CSharpType.BigInteger).Node, CSharpType.BigInteger);
        }

        var value = BindValue(member.Expression);
        return (value.Type, name) is (ListType { IsArray: true }, "Length") or (ListType { IsArray: false }, "Count") or (SimpleType { Name: "string" }, "Length")
            ? new Value(new Length(location, value.Node), CSharpType.Int)
            : throw Errors.At(member, $"'{value.Type}' has no supported member '{name}'.");

        ScriptCompileException UnknownMember() => Errors.At(member, $"'{member.Expression}.{name}' is not supported.");
    }

    /// <returns>A value with the type <see cref="CSharpType.Void" /> if the call has no result.</returns>
    private Value BindCall(InvocationExpressionSyntax call)
    {
        var location = Errors.LocationOf(call);
        switch (call.Expression)
        {
            case IdentifierNameSyntax { Identifier.ValueText: var name }:
                if (m_scopes.Find(name) is { } local && !(m_methods.ContainsKey(name) && !local.IsDeclared))
                    throw Errors.At(call, $"'{name}' is not a method.");
                if (m_methods.TryGetValue(name, out var method) && m_isStatic && !method.IsStatic)
                    throw Errors.At(call, $"A 'static' function cannot call '{name}', which is not 'static'.");
                return method is not null
                    ? new Value(new Call(location, method.Function, BindArguments(call, name, method.ParameterTypes)), method.Result)
                    : throw Errors.At(call, $"There is no method or hook '{name}'.");
            case MemberAccessExpressionSyntax { RawKind: (int)SyntaxKind.SimpleMemberAccessExpression, Name: IdentifierNameSyntax { Identifier.ValueText: var name } } member:
                if (member.Expression is IdentifierNameSyntax { Identifier.ValueText: var group } && m_scopes.Find(group) is null)
                    return BindHookCall(call, group, name);
                if (member.Expression is PredefinedTypeSyntax { Keyword.RawKind: (int)SyntaxKind.StringKeyword } && name == "CompareOrdinal")
                    return BindCompareOrdinal(call);
                return BindMethodCall(call, BindValue(member.Expression), name);
            default:
                throw Errors.At(call, "Only methods, hooks, and the methods of lists can be called.");
        }
    }

    private Value BindHookCall(InvocationExpressionSyntax call, string group, string name)
    {
        if (IsWriteLine(call))
            throw Errors.At(call, "Console.WriteLine has no result.");
        if (m_hooks.Find($"{group}::{name}") is not { } hook)
            throw Errors.At(call, $"There is no method or hook '{group}.{name}'. Hooks are declared with a comment: // hook {group}::{name}(int) -> int");

        var location = Errors.LocationOf(call);
        var node = new HookCall(location, hook.Signature, BindArguments(call, $"{group}.{name}", hook.Parameters));
        // The application may return a number of any size.
        return new Value(hook.Result is NumberType type ? new RangeCheck(location, node, type.Lowest, type.Highest) : node, hook.Result);
    }

    private Value BindMethodCall(InvocationExpressionSyntax call, Value target, string name)
    {
        var location = Errors.LocationOf(call);
        switch (target.Type, name)
        {
            case (ListType { IsArray: false } list, "Add"):
                return new Value(new Append(location, target.Node, BindArguments(call, name, [list.Element])[0]), CSharpType.Void);
            case (ListType { IsArray: false }, "RemoveAt"):
                return new Value(new RemoveAt(location, target.Node, BindArguments(call, name, [CSharpType.Int])[0]), CSharpType.Void);
            case (not ListType, "ToString"):
                BindArguments(call, name, []);
                return target.Type == CSharpType.Bool ? Operators.ToText(target) : Operators.Join(location, name, Value.Of(location, "") with { Constant = null }, target);
            default:
                throw Errors.At(call, $"'{target.Type}' has no supported method '{name}'.");
        }
    }

    private Value BindCompareOrdinal(InvocationExpressionSyntax call)
    {
        var location = Errors.LocationOf(call);
        var arguments = BindArguments(call, "CompareOrdinal", [CSharpType.String, CSharpType.String]);
        var left = new Variable(null, ValueKind.String);
        var right = new Variable(null, ValueKind.String);
        return new Value(new Sequence(location, [new Assignment(location, left, arguments[0]), new Assignment(location, right, arguments[1])],
            new Conditional(location, Compare(ComparisonOperator.Less), Number(-1),
                new Conditional(location, Compare(ComparisonOperator.Equal), Number(0), Number(1)))), CSharpType.Int);

        Comparison Compare(ComparisonOperator op) => new(location, op, "CompareOrdinal", new VariableValue(location, left), new VariableValue(location, right));
        Expression Number(int value) => Value.Of(location, value, CSharpType.Int).Node;
    }

    private Expression[] BindArguments(InvocationExpressionSyntax call, string name, IReadOnlyList<CSharpType> types)
    {
        var arguments = call.ArgumentList.Arguments;
        if (arguments.Count != types.Count)
            throw Errors.At(call, $"'{name}' takes {types.Count} argument{(types.Count == 1 ? "" : "s")}, not {arguments.Count}.");
        return [.. arguments.Select((argument, i) => BindTo(CheckArgument(argument), types[i]).Node)];
    }

    private Value BindArgument(ArgumentSyntax argument) => BindValue(CheckArgument(argument));

    private static ExpressionSyntax CheckArgument(ArgumentSyntax argument)
        => argument.NameColon is null && argument.RefKindKeyword.IsKind(SyntaxKind.None)
            ? argument.Expression
            : throw Errors.At(argument, "An argument can only be a value, without a name, 'ref', 'out' or 'in'.");
}
