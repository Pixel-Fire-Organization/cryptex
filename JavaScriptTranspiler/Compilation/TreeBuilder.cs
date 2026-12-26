using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using Acornima;
using Acornima.Ast;
using Cryptex.Compiler;
using Cryptex.VM.Execution;
using BinaryOperator = Cryptex.Compiler.Tree.BinaryOperator;
using ComparisonOperator = Cryptex.Compiler.Tree.ComparisonOperator;
using Tree = Cryptex.Compiler.Tree;
using UnaryOperator = Cryptex.Compiler.Tree.UnaryOperator;

namespace JavaScriptTranspiler.Compilation;

/// <summary>
///     Turns the syntax tree of JavaScript into the form that all front ends share. Everything that only JavaScript
///     has is decided here: names, scopes, constants, literals and what the subset leaves out.
/// </summary>
internal sealed class TreeBuilder
{
    private sealed class Binding(string name, Tree.Variable? variable = null)
    {
        public readonly Tree.Variable Variable = variable ?? new Tree.Variable(name);
        public bool IsDeclared;
        public bool IsConstant;

        /// <summary>The value of a <c>const</c> with a literal, which functions can use.</summary>
        public Literal? Literal;

        public bool IsNegated;
    }

    private readonly Dictionary<string, (Tree.Function Function, FunctionDeclaration Node)> m_functions = [];
    private readonly HookTable m_hooks;
    private List<Dictionary<string, Binding>> m_scopes = [];
    private Dictionary<string, Binding>? m_outerScope;
    private int m_loopDepth;

    private TreeBuilder(HookTable hooks) => m_hooks = hooks;

    internal static Tree.Program Build(Acornima.Ast.Program program, HookTable hooks, string name)
    {
        var builder = new TreeBuilder(hooks);
        // Before everything else, because a function can be called further up than it is declared.
        foreach (var node in program.Body.OfType<FunctionDeclaration>())
            builder.DeclareFunction(node);

        var main = new Tree.Function("main") { Body = builder.Scope(program.Body) };
        return new Tree.Program(name, [main, .. builder.m_functions.Values.Select(f => f.Function)]) { Hooks = hooks.Signatures };
    }

    private void DeclareFunction(FunctionDeclaration node)
    {
        var name = node.Id!.Name;
        if (node.Async || node.Generator)
            throw Error(node, "Only plain functions are supported, without 'async' and '*'.");

        var parameters = node.Params.Select(parameter => parameter is Identifier id
            ? new Tree.Variable(id.Name)
            : throw Error(parameter, "A parameter can only be a name, without a default value, '...' or a pattern."));
        if (!m_functions.TryAdd(name, (new Tree.Function(name, At(node)) { Parameters = [.. parameters] }, node)))
            throw Error(node, $"The function '{name}' is declared twice.");
    }

    private void BuildFunction(FunctionDeclaration node)
    {
        var function = m_functions[node.Id!.Name].Function;

        // A function has its own variables and does not see those around it.
        var outer = m_scopes;
        m_outerScope = outer[0];
        m_scopes = [[]];
        foreach (var parameter in function.Parameters)
            m_scopes[0][parameter.Name!] = new Binding(parameter.Name!, parameter) { IsDeclared = true };
        function.Body = Scope(node.Body.Body);
        m_scopes = outer;
        m_outerScope = null;
    }

    private Tree.Statement[] Scope(in NodeList<Statement> statements)
    {
        EnterScope(statements);
        Tree.Statement[] result = [.. statements.Select(Statement)];
        LeaveScope();
        return result;
    }

    private Tree.Statement Statement(Statement node)
    {
        EnsureStack(node);
        var location = At(node);
        switch (node)
        {
            case VariableDeclaration declaration:
                return Declare(declaration);
            case Directive:
            case EmptyStatement:
                return new Tree.Block(location, []);
            case FunctionDeclaration function when m_outerScope is null && m_scopes.Count == 1:
                BuildFunction(function);
                return new Tree.Block(location, []);
            case FunctionDeclaration:
                throw Error(node, "A function can only be declared at the top level.");
            case ExpressionStatement { Expression: CallExpression call } when IsConsoleLog(call):
                return Print(location, call);
            case ExpressionStatement statement:
                return new Tree.Evaluate(location, Expression(statement.Expression));
            case BlockStatement block:
                return new Tree.Block(location, Scope(block.Body));
            case IfStatement branch:
                return new Tree.If(location, Expression(branch.Test), Statement(branch.Consequent),
                    branch.Alternate is null ? null : Statement(branch.Alternate));
            case WhileStatement loop:
                return new Tree.Loop(location, Expression(loop.Test), Body(loop.Body));
            case DoWhileStatement loop:
            {
                var body = Body(loop.Body);
                return new Tree.Loop(location, Expression(loop.Test), body, ChecksFirst: false);
            }
            case ForStatement loop:
                return For(loop);
            case ForOfStatement loop:
                return ForOf(loop);
            case BreakStatement { Label: null } when m_loopDepth > 0:
                return new Tree.Break(location);
            case ContinueStatement { Label: null } when m_loopDepth > 0:
                return new Tree.Continue(location);
            case ReturnStatement result:
                return Return(result);
            default:
                throw Error(node, $"{node.TypeText} is not supported.");
        }
    }

    private Tree.Block Declare(VariableDeclaration declaration)
    {
        if (declaration.Kind is not (VariableDeclarationKind.Let or VariableDeclarationKind.Const))
            throw Error(declaration, "'var' is not supported; use 'let' or 'const'.");

        var location = At(declaration);
        List<Tree.Statement> assignments = [];
        foreach (var declarator in declaration.Declarations)
        {
            if (declarator.Id is not Identifier id)
                throw Error(declarator, "Destructuring is not supported.");
            if (declarator.Init is null)
                throw Error(declarator, $"'{id.Name}' needs an initial value, which fixes its type.");

            var value = Expression(declarator.Init);

            var binding = m_scopes[^1][id.Name];
            binding.IsDeclared = true;
            binding.IsConstant = declaration.Kind == VariableDeclarationKind.Const;
            assignments.Add(new Tree.Evaluate(location, new Tree.Assignment(At(declarator), binding.Variable, value)));
        }

        return new Tree.Block(location, assignments);
    }

    private bool IsConsoleLog(CallExpression call) => call.Callee is MemberExpression
    {
        Computed: false,
        Object: Identifier { Name: "console" },
        Property: Identifier { Name: "log" }
    } && Find("console") is null;

    private Tree.Print Print(CodeLocation location, CallExpression call)
    {
        if (call.Arguments.Count != 1)
            throw Error(call, "console.log takes exactly one argument.");

        return new Tree.Print(location, Expression(call.Arguments[0]));
    }

    private Tree.Block For(ForStatement loop)
    {
        var location = At(loop);
        List<Tree.Statement> statements = [];

        EnterScope(loop.Init is null ? [] : [loop.Init]);
        if (loop.Init is VariableDeclaration declaration)
            statements.Add(Declare(declaration));
        else if (loop.Init is Expression init)
            statements.Add(new Tree.Evaluate(At(init), Expression(init)));

        var condition = loop.Test is null ? null : Expression(loop.Test);
        var body = Body(loop.Body);
        var update = loop.Update is null ? null : new Tree.Evaluate(At(loop.Update), Expression(loop.Update));
        statements.Add(new Tree.Loop(location, condition, body, update));
        LeaveScope();

        return new Tree.Block(location, statements);
    }

    private Tree.ForEach ForOf(ForOfStatement loop)
    {
        if (loop.Await)
            throw Error(loop, "'await' is not supported.");
        if (loop.Left is not VariableDeclaration { Kind: VariableDeclarationKind.Let or VariableDeclarationKind.Const } declaration
            || declaration.Declarations[0].Id is not Identifier id)
            throw Error(loop.Left, "'for of' needs a new variable, declared with 'let' or 'const'.");

        // The name is known on the right side already, but cannot be used there.
        EnterScope([declaration]);
        var list = Expression(loop.Right);
        var binding = m_scopes[^1][id.Name];
        binding.IsDeclared = true;
        binding.IsConstant = declaration.Kind == VariableDeclarationKind.Const;
        var body = Body(loop.Body);
        LeaveScope();

        return new Tree.ForEach(At(loop), binding.Variable, list, body);
    }

    private Tree.Statement Body(Statement body)
    {
        m_loopDepth++;
        var result = Statement(body);
        m_loopDepth--;
        return result;
    }

    private Tree.Statement Return(ReturnStatement result)
    {
        if (m_outerScope is not null)
            return new Tree.Return(At(result), result.Argument is null ? null : Expression(result.Argument));

        if (result.Argument is null)
            return new Tree.Exit(At(result), 0);

        if (result.Argument is not Literal literal || Constant(literal) is not { IsInteger: true } code)
            throw Error(result, "Outside of a function 'return' only takes an integer literal, which becomes the exit code.");

        return new Tree.Exit(At(result), code.AsInteger());
    }

    private Tree.Expression Expression(Expression expression)
    {
        EnsureStack(expression);
        var location = At(expression);
        switch (expression)
        {
            case Literal literal:
                return Constant(location, Constant(literal), literal is BooleanLiteral);
            case Identifier id:
                return Variable(id);
            case TemplateLiteral template:
                return Join(template);
            case ArrayExpression array:
                return new Tree.NewList(location, [.. array.Elements.Select(element => element is null or SpreadElement
                    ? throw Error(array, "An array can only list its elements, without gaps and '...'.")
                    : Expression(element))]);
            case MemberExpression member:
                return Member(member);
            case CallExpression call:
                return Call(call);
            case LogicalExpression { Operator: Operator.LogicalAnd or Operator.LogicalOr } logical:
                return new Tree.Logical(location, logical.Operator == Operator.LogicalAnd, Expression(logical.Left), Expression(logical.Right));
            case LogicalExpression logical:
                throw Unsupported(logical, LogicalExpression.OperatorToString(logical.Operator));
            case BinaryExpression binary:
                return Binary(binary);
            case UpdateExpression { Argument: MemberExpression member } update:
                return UpdateElement(update, member);
            case UpdateExpression update:
                return new Tree.Step(location, Writable(update.Argument), update.Operator == Operator.Increment, update.Prefix,
                    UpdateExpression.OperatorToString(update.Operator)!);
            case UnaryExpression unary:
                return Unary(unary);
            case AssignmentExpression assignment:
                return Assign(assignment);
            default:
                throw Error(expression, $"{expression.TypeText} is not supported.");
        }
    }

    private Tree.Expression Variable(Identifier id)
    {
        var location = At(id);
        if (Find(id.Name) is null && m_outerScope?.GetValueOrDefault(id.Name) is { } outer)
        {
            if (outer.Literal is null)
                throw Error(id, $"'{id.Name}' is declared outside of the function. Only a 'const' with a literal can be used there; pass others as an argument.");

            var value = Constant(outer.Literal);
            return Constant(location, outer.IsNegated ? Negate(value) : value, outer.Literal is BooleanLiteral && !outer.IsNegated);
        }

        return new Tree.VariableValue(location, Lookup(id).Variable);
    }

    private Tree.Expression Join(TemplateLiteral template)
    {
        Tree.Expression result = Constant(At(template), VMValue.FromString(template.Quasis[0].Value.Cooked!), false);
        for (var i = 0; i < template.Expressions.Count; i++)
        {
            var value = template.Expressions[i];
            result = new Tree.Binary(At(value), BinaryOperator.AddOrJoin, "${}", result, Expression(value));
            if (template.Quasis[i + 1].Value.Cooked is { Length: > 0 } text)
                result = new Tree.Binary(At(value), BinaryOperator.AddOrJoin, "${}", result, Constant(At(value), VMValue.FromString(text), false));
        }

        return result;
    }

    private Tree.Expression Member(MemberExpression member)
    {
        if (member.Computed)
            return new Tree.Element(At(member), Expression(member.Object), Expression(member.Property));

        return member.Property is Identifier { Name: "length" }
            ? new Tree.Length(At(member), Expression(member.Object))
            : throw Error(member, $"The property '{((Identifier)member.Property).Name}' is not supported.");
    }

    private Tree.Expression Call(CallExpression call)
    {
        if (call.Arguments.FirstOrDefault(argument => argument is SpreadElement) is { } spread)
            throw Error(spread, "'...' is not supported.");

        switch (call.Callee)
        {
            case Identifier id when Find(id.Name) is null && m_outerScope?.ContainsKey(id.Name) is not true:
                return m_functions.TryGetValue(id.Name, out var target)
                    ? new Tree.Call(At(call), target.Function, Arguments(call))
                    : throw Error(call, $"There is no function or hook '{id.Name}'.");
            case MemberExpression { Computed: false, Property: Identifier method } member:
                return member.Object is Identifier group && Find(group.Name) is null && m_outerScope?.ContainsKey(group.Name) is not true
                    ? CallHook(call, group.Name, method.Name)
                    : CallMethod(call, member.Object, method.Name);
            default:
                throw Error(call, "Only functions, hooks and the methods of arrays and strings can be called.");
        }
    }

    private Tree.HookCall CallHook(CallExpression call, string group, string name)
    {
        if (IsConsoleLog(call))
            throw Error(call, "console.log has no result.");

        return m_hooks.Find($"{group}::{name}") is { } hook
            ? new Tree.HookCall(At(call), hook, Arguments(call))
            : throw Error(call, $"There is no function or hook '{group}.{name}'. Hooks are declared with a comment: // hook {group}::{name}(int) -> int");
    }

    private Tree.Expression CallMethod(CallExpression call, Expression target, string name)
    {
        var location = At(call);
        var self = Expression(target);
        return (name, Arguments(call)) switch
        {
            ("push", [var value]) => new Tree.Append(location, self, value),
            ("pop", []) => new Tree.RemoveLast(location, self),
            ("charCodeAt", [var index]) => new Tree.CharacterCode(location, self, index),
            ("push" or "charCodeAt", _) => throw Error(call, $"'{name}' takes exactly one argument."),
            ("pop", _) => throw Error(call, "'pop' takes no arguments."),
            _ => throw Error(call, $"The method '{name}' is not supported.")
        };
    }

    private Tree.Expression[] Arguments(CallExpression call) => [.. call.Arguments.Select(Expression)];

    // The list and the index are evaluated only once, so they go to variables that are not in the source.
    private Tree.Sequence ChangeElement(CodeLocation location, MemberExpression member, bool returnsOldValue,
        Func<Tree.Expression, Tree.Expression> change)
    {
        CheckElement(member);
        var list = new Tree.Variable(null);
        var index = new Tree.Variable(null);
        var old = new Tree.Variable(null);
        var changed = new Tree.SetElement(location, Value(list), Value(index), change(Value(old)));

        List<Tree.Expression> effects =
        [
            new Tree.Assignment(location, list, Expression(member.Object)),
            new Tree.Assignment(location, index, Expression(member.Property)),
            new Tree.Assignment(location, old, new Tree.Element(location, Value(list), Value(index)))
        ];
        if (!returnsOldValue)
            return new Tree.Sequence(location, effects, changed);

        effects.Add(changed);
        return new Tree.Sequence(location, effects, Value(old));

        Tree.VariableValue Value(Tree.Variable variable) => new(location, variable);
    }

    private Tree.Sequence UpdateElement(UpdateExpression update, MemberExpression member)
    {
        var location = At(update);
        var symbol = UpdateExpression.OperatorToString(update.Operator)!;
        // The sign makes sure that a string is refused.
        return ChangeElement(location, member, !update.Prefix, old => new Tree.Binary(location,
            update.Operator == Operator.Increment ? BinaryOperator.Add : BinaryOperator.Subtract, symbol,
            new Tree.Unary(location, UnaryOperator.Plus, symbol, old), Constant(location, VMValue.FromInteger(1), false)));
    }

    private static void CheckElement(MemberExpression member)
    {
        if (!member.Computed)
            throw Error(member, "Only variables and elements can be assigned.");
    }

    private Tree.Expression Binary(BinaryExpression binary)
    {
        var symbol = NonLogicalBinaryExpression.OperatorToString(binary.Operator)!;
        ComparisonOperator? comparison = binary.Operator switch
        {
            Operator.Equality or Operator.StrictEquality => ComparisonOperator.Equal,
            Operator.Inequality or Operator.StrictInequality => ComparisonOperator.NotEqual,
            Operator.LessThan => ComparisonOperator.Less,
            Operator.LessThanOrEqual => ComparisonOperator.LessOrEqual,
            Operator.GreaterThan => ComparisonOperator.Greater,
            Operator.GreaterThanOrEqual => ComparisonOperator.GreaterOrEqual,
            _ => null
        };

        return comparison is { } op
            ? new Tree.Comparison(At(binary), op, symbol, Expression(binary.Left), Expression(binary.Right))
            : new Tree.Binary(At(binary), Arithmetic(binary, binary.Operator, symbol), symbol, Expression(binary.Left), Expression(binary.Right));
    }

    private Tree.Expression Unary(UnaryExpression unary)
    {
        var symbol = NonUpdateUnaryExpression.OperatorToString(unary.Operator)!;
        if (unary.Operator == Operator.LogicalNot)
            return new Tree.Not(At(unary), Expression(unary.Argument));

        var op = unary.Operator switch
        {
            Operator.UnaryPlus => UnaryOperator.Plus,
            Operator.UnaryNegation => UnaryOperator.Negate,
            Operator.BitwiseNot => UnaryOperator.BitwiseNot,
            _ => throw Unsupported(unary, symbol)
        };

        // A number with a sign is a constant too, so that it can become a float.
        if ((op is not UnaryOperator.BitwiseNot && unary.Argument is NumericLiteral or BigIntLiteral)
            || (op is UnaryOperator.Negate && unary.Argument is BooleanLiteral))
        {
            var value = Constant((Literal)unary.Argument);
            return Constant(At(unary), op is UnaryOperator.Negate ? Negate(value) : value, false);
        }

        return new Tree.Unary(At(unary), op, symbol, Expression(unary.Argument));
    }

    private static VMValue Negate(VMValue value)
        => value.IsInteger ? VMValue.FromInteger(-value.AsInteger()) : VMValue.FromFloat(-value.AsFloat());

    private Tree.Expression Assign(AssignmentExpression assignment)
    {
        var location = At(assignment);
        if (assignment.Left is MemberExpression member)
            return AssignElement(assignment, member);

        var variable = Writable(assignment.Left);
        if (assignment.Operator == Operator.Assignment)
            return new Tree.Assignment(location, variable, Expression(assignment.Right));

        // "a += b" is "a = a + b". The left side has no effects that could happen twice.
        var op = Arithmetic(assignment, WithoutAssignment(assignment), out var symbol);
        return new Tree.Assignment(location, variable,
            new Tree.Binary(location, op, symbol, new Tree.VariableValue(location, variable), Expression(assignment.Right)));
    }

    private Tree.Expression AssignElement(AssignmentExpression assignment, MemberExpression member)
    {
        var location = At(assignment);
        CheckElement(member);
        if (assignment.Operator == Operator.Assignment)
            return new Tree.SetElement(location, Expression(member.Object), Expression(member.Property), Expression(assignment.Right));

        var op = Arithmetic(assignment, WithoutAssignment(assignment), out var symbol);
        return ChangeElement(location, member, false, old => new Tree.Binary(location, op, symbol, old, Expression(assignment.Right)));
    }

    private static BinaryOperator Arithmetic(Node node, Operator op, out string symbol)
    {
        symbol = NonLogicalBinaryExpression.OperatorToString(op)!;
        return Arithmetic(node, op, symbol);
    }

    private static BinaryOperator Arithmetic(Node node, Operator op, string symbol) => op switch
    {
        Operator.Addition => BinaryOperator.AddOrJoin,
        Operator.Subtraction => BinaryOperator.Subtract,
        Operator.Multiplication => BinaryOperator.Multiply,
        Operator.Division => BinaryOperator.Divide,
        Operator.Remainder => BinaryOperator.Remainder,
        Operator.BitwiseAnd => BinaryOperator.And,
        Operator.BitwiseOr => BinaryOperator.Or,
        Operator.BitwiseXor => BinaryOperator.Xor,
        Operator.LeftShift => BinaryOperator.ShiftLeft,
        Operator.RightShift => BinaryOperator.ShiftRight,
        Operator.UnsignedRightShift => throw Error(node, "'>>>' is not supported because integers are unbounded and have no highest bit."),
        _ => throw Unsupported(node, symbol)
    };

    private static Operator WithoutAssignment(AssignmentExpression assignment) => assignment.Operator switch
    {
        Operator.AdditionAssignment => Operator.Addition,
        Operator.SubtractionAssignment => Operator.Subtraction,
        Operator.MultiplicationAssignment => Operator.Multiplication,
        Operator.DivisionAssignment => Operator.Division,
        Operator.RemainderAssignment => Operator.Remainder,
        Operator.BitwiseAndAssignment => Operator.BitwiseAnd,
        Operator.BitwiseOrAssignment => Operator.BitwiseOr,
        Operator.BitwiseXorAssignment => Operator.BitwiseXor,
        Operator.LeftShiftAssignment => Operator.LeftShift,
        Operator.RightShiftAssignment => Operator.RightShift,
        Operator.UnsignedRightShiftAssignment => Operator.UnsignedRightShift,
        _ => throw Unsupported(assignment, AssignmentExpression.OperatorToString(assignment.Operator))
    };

    private static Tree.Constant Constant(CodeLocation location, VMValue value, bool isBoolean) => new(location, value,
        isBoolean ? ValueKind.Boolean
        : value.IsInteger ? ValueKind.Integer
        : value.IsFloat ? ValueKind.Float
        : ValueKind.String);

    private static VMValue Constant(Literal literal)
    {
        switch (literal)
        {
            case BooleanLiteral boolean:
                return VMValue.FromInteger(boolean.Value ? 1 : 0);
            case StringLiteral text:
                return VMValue.FromString(text.Value);
        }

        // The raw text is the only way to tell 10 from 10.0.
        var raw = literal.Raw.Replace("_", "");
        if (literal is not (NumericLiteral or BigIntLiteral) ||
            (raw.Length > 1 && raw[0] == '0' && char.IsAsciiLetterOrDigit(raw[1]) && raw[1] is not ('e' or 'E' or 'n')))
            throw Error(literal, $"The literal {literal.Raw} is not supported; use decimal numbers, strings or booleans.");

        if (!raw.Contains('.') && !raw.Contains('e') && !raw.Contains('E'))
            return VMValue.FromInteger(BigInteger.Parse(raw.TrimEnd('n'), CultureInfo.InvariantCulture));

        if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            throw Error(literal, $"The number {literal.Raw} is out of range.");

        return VMValue.FromFloat(number);
    }

    // Names are registered on entry so that a use before "let" cannot silently reach an outer variable.
    private void EnterScope(IEnumerable<Node> statements)
    {
        var scope = new Dictionary<string, Binding>();
        foreach (var declaration in statements.OfType<VariableDeclaration>())
        foreach (var declarator in declaration.Declarations)
            if (declarator.Id is Identifier id)
                scope[id.Name] = new Binding(id.Name)
                {
                    Literal = declaration.Kind != VariableDeclarationKind.Const ? null
                        : declarator.Init is UnaryExpression { Operator: Operator.UnaryNegation, Argument: NumericLiteral or BigIntLiteral } negative ? (Literal)negative.Argument
                        : declarator.Init as Literal,
                    IsNegated = declarator.Init is UnaryExpression
                };

        m_scopes.Add(scope);
    }

    private void LeaveScope() => m_scopes.RemoveAt(m_scopes.Count - 1);

    private Binding? Find(string name)
    {
        for (var i = m_scopes.Count - 1; i >= 0; i--)
            if (m_scopes[i].TryGetValue(name, out var binding))
                return binding;

        return null;
    }

    private Binding Lookup(Identifier id)
    {
        if (Find(id.Name) is { IsDeclared: true } binding)
            return binding;

        throw Error(id, m_functions.ContainsKey(id.Name) && Find(id.Name) is null
            ? $"'{id.Name}' is a function, which cannot be used as a value."
            : m_outerScope?.ContainsKey(id.Name) is true && Find(id.Name) is null
                ? $"'{id.Name}' is declared outside of the function and cannot be changed there."
                : $"'{id.Name}' is not declared at this point.");
    }

    private Tree.Variable Writable(Node target)
    {
        if (target is not Identifier id)
            throw Error(target, "Only variables and elements can be assigned.");

        var binding = Lookup(id);
        return binding.IsConstant ? throw Error(target, $"'{id.Name}' is a constant.") : binding.Variable;
    }

    // The parser reads long chains such as "1 + 1 + ..." without recursion, but walking them here needs the stack,
    // and running out of it would end the host process.
    private static void EnsureStack(Node node)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw Error(node, "The code is nested too deeply.");
    }

    private static CodeLocation At(Node node) => new(node.Location.Start.Line, node.Location.Start.Column + 1);

    private static ScriptCompileException Unsupported(Node node, string? symbol) => Error(node, $"'{symbol}' is not supported.");

    private static ScriptCompileException Error(Node node, string message) => new(message, At(node));
}
