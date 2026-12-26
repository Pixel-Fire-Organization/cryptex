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
    private sealed class Binding(string name)
    {
        public readonly Tree.Variable Variable = new(name);
        public bool IsDeclared;
        public bool IsConstant;
    }

    private readonly List<Dictionary<string, Binding>> m_scopes = [];
    private int m_loopDepth;

    internal static Tree.Program Build(Acornima.Ast.Program program, string name)
    {
        var builder = new TreeBuilder();
        return new Tree.Program(name, [new Tree.Function("main", builder.Scope(program.Body))]);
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
            case ExpressionStatement { Expression: CallExpression call }:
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

    private Tree.Print Print(CodeLocation location, CallExpression call)
    {
        if (call.Callee is not MemberExpression
            {
                Computed: false,
                Object: Identifier { Name: "console" },
                Property: Identifier { Name: "log" }
            } || Find("console") is not null)
            throw Error(call, "Only console.log can be called; functions and hooks are not supported yet.");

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

    private Tree.Statement Body(Statement body)
    {
        m_loopDepth++;
        var result = Statement(body);
        m_loopDepth--;
        return result;
    }

    private static Tree.Exit Return(ReturnStatement result)
    {
        if (result.Argument is null)
            return new Tree.Exit(At(result), 0);

        if (result.Argument is not Literal literal || Constant(literal) is not { IsInteger: true } code)
            throw Error(result, "'return' only takes an integer literal, which becomes the exit code.");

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
                return new Tree.VariableValue(location, Lookup(id).Variable);
            case LogicalExpression { Operator: Operator.LogicalAnd or Operator.LogicalOr } logical:
                return new Tree.Logical(location, logical.Operator == Operator.LogicalAnd, Expression(logical.Left), Expression(logical.Right));
            case LogicalExpression logical:
                throw Unsupported(logical, LogicalExpression.OperatorToString(logical.Operator));
            case BinaryExpression binary:
                return Binary(binary);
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
            if (op is UnaryOperator.Negate)
                value = value.IsInteger ? VMValue.FromInteger(-value.AsInteger()) : VMValue.FromFloat(-value.AsFloat());
            return Constant(At(unary), value, false);
        }

        return new Tree.Unary(At(unary), op, symbol, Expression(unary.Argument));
    }

    private Tree.Assignment Assign(AssignmentExpression assignment)
    {
        var location = At(assignment);
        var variable = Writable(assignment.Left);
        if (assignment.Operator == Operator.Assignment)
            return new Tree.Assignment(location, variable, Expression(assignment.Right));

        // "a += b" is "a = a + b". The left side has no effects that could happen twice.
        var op = Arithmetic(assignment, WithoutAssignment(assignment), out var symbol);
        return new Tree.Assignment(location, variable,
            new Tree.Binary(location, op, symbol, new Tree.VariableValue(location, variable), Expression(assignment.Right)));
    }

    private static BinaryOperator Arithmetic(Node node, Operator op, out string symbol)
    {
        symbol = NonLogicalBinaryExpression.OperatorToString(op)!;
        return Arithmetic(node, op, symbol);
    }

    private static BinaryOperator Arithmetic(Node node, Operator op, string symbol) => op switch
    {
        Operator.Addition => BinaryOperator.Add,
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
                scope[id.Name] = new Binding(id.Name);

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

    private Binding Lookup(Identifier id) => Find(id.Name) is { IsDeclared: true } binding
        ? binding
        : throw Error(id, $"'{id.Name}' is not declared at this point.");

    private Tree.Variable Writable(Node target)
    {
        if (target is not Identifier id)
            throw Error(target, "Only variables can be assigned.");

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
