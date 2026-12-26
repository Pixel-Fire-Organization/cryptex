using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts;
using JavaScriptTranspiler.Data;
using JavaScriptTranspiler.Data.Declarations;
using JavaScriptTranspiler.Data.Expressions;
using JavaScriptTranspiler.Data.Statements;

namespace JavaScriptTranspiler.Compilation;

internal sealed class CodeGenerator
{
    // The VM has separate integer and float instructions, so every value needs a kind known at compile time.
    private enum Kind
    {
        Integer,
        Float,
        String,
        Boolean
    }

    private readonly record struct Operand(int Slot, Kind Kind, VMValue? Literal = null);

    private sealed class Variable
    {
        public bool IsDeclared;
        public bool IsConstant;
        public int Slot;
        public Kind Kind;
    }

    private sealed class Label
    {
        public int Target = -1;
        public readonly List<(int Index, OpCodes Code)> References = [];
    }

    private readonly record struct Loop(Label Break, Label Continue);

    private readonly string m_source;
    private readonly ScriptComposer m_script;
    private readonly ScriptChunkComposer m_code = new("main");
    private readonly Dictionary<(VMValueKind, string), int> m_constants = [];
    private readonly List<Dictionary<string, Variable>> m_scopes = [];
    private readonly Stack<Loop> m_loops = new();
    private readonly List<Label> m_labels = [];
    private readonly int m_highestSlot;
    private int m_nextSlot;

    public CodeGenerator(string source, string name, int highestSlot)
    {
        m_source = source;
        m_highestSlot = highestSlot;
        m_script = ScriptComposer.Create(name);
    }

    public Script Generate(ProgramNode program)
    {
        EnterScope(program.Body);
        foreach (var node in program.Body)
        {
            Statement(node);
            if (m_nextSlot - 1 > m_highestSlot)
                throw Error(node, $"The script needs more than the {m_highestSlot + 1L} slots that are allowed.");
        }

        // Jumps past the last statement need an instruction to land on.
        Exit(0);
        PatchJumps();

        return m_script.AddChunk(m_code.Build()).Build();
    }

    private void Statement(INode node)
    {
        switch (node)
        {
            case VariableDeclaration declaration:
                Declare(declaration);
                break;
            case ExpressionStatement { Directive: not null }:
            case EmptyStatement:
                break;
            case ExpressionStatement { Expression: CallExpression call }:
                Print(call);
                break;
            case ExpressionStatement statement:
                Evaluate(statement.Expression);
                break;
            case BlockStatement block:
                EnterScope(block.Body);
                foreach (var child in block.Body)
                    Statement(child);
                LeaveScope();
                break;
            case IfStatement branch:
                If(branch);
                break;
            case WhileStatement loop:
                While(loop);
                break;
            case DoWhileStatement loop:
                DoWhile(loop);
                break;
            case ForStatement loop:
                For(loop);
                break;
            case BreakStatement { Label: null } when m_loops.Count > 0:
                Jump(OpCodes.Jmp, m_loops.Peek().Break);
                break;
            case ContinueStatement { Label: null } when m_loops.Count > 0:
                Jump(OpCodes.Jmp, m_loops.Peek().Continue);
                break;
            case ReturnStatement result:
                Return(result);
                break;
            default:
                throw Error(node, $"{node.Type} is not supported.");
        }
    }

    private void Declare(VariableDeclaration declaration)
    {
        if (declaration.Kind is not ("let" or "const"))
            throw Error(declaration, $"'{declaration.Kind}' is not supported; use 'let' or 'const'.");

        foreach (var declarator in declaration.Declarations)
        {
            if (declarator.Id is not Identifier id)
                throw Error(declarator, "Destructuring is not supported.");
            if (declarator.Init is null)
                throw Error(declarator, $"'{id.Name}' needs an initial value, which fixes its type.");

            var value = Evaluate(declarator.Init);

            var variable = m_scopes[^1][id.Name];
            variable.IsDeclared = true;
            variable.IsConstant = declaration.Kind == "const";
            variable.Kind = value.Kind;
            variable.Slot = m_nextSlot++;
            Copy(variable.Slot, value.Slot);
        }
    }

    private void Print(CallExpression call)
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

        var value = Evaluate(call.Arguments[0]);
        if (value.Kind == Kind.Boolean)
            throw Error(call, "Printing a boolean is not supported; the VM would print 1 or 0.");

        Emit(OpCodes.Print, Slot(value.Slot));
    }

    private void If(IfStatement branch)
    {
        var otherwise = NewLabel();
        var end = NewLabel();

        Condition(branch.Test, false, otherwise);
        Statement(branch.Consequent);

        if (branch.Alternate is null)
        {
            Mark(otherwise);
            return;
        }

        Jump(OpCodes.Jmp, end);
        Mark(otherwise);
        Statement(branch.Alternate);
        Mark(end);
    }

    private void While(WhileStatement loop)
    {
        var top = NewLabel();
        var end = NewLabel();

        Mark(top);
        Condition(loop.Test, false, end);
        Body(loop.Body, new Loop(end, top));
        Jump(OpCodes.Jmp, top);
        Mark(end);
    }

    private void DoWhile(DoWhileStatement loop)
    {
        var top = NewLabel();
        var test = NewLabel();
        var end = NewLabel();

        Mark(top);
        Body(loop.Body, new Loop(end, test));
        Mark(test);
        Condition(loop.Test, true, top);
        Mark(end);
    }

    private void For(ForStatement loop)
    {
        var top = NewLabel();
        var update = NewLabel();
        var end = NewLabel();

        EnterScope(loop.Init is null ? [] : [loop.Init]);

        if (loop.Init is VariableDeclaration declaration)
            Declare(declaration);
        else if (loop.Init is IExpression init)
            Evaluate(init);

        Mark(top);
        if (loop.Test is not null)
            Condition(loop.Test, false, end);
        Body(loop.Body, new Loop(end, update));
        Mark(update);
        if (loop.Update is not null)
            Evaluate(loop.Update);
        Jump(OpCodes.Jmp, top);
        Mark(end);

        LeaveScope();
    }

    private void Body(IStatement body, Loop loop)
    {
        m_loops.Push(loop);
        Statement(body);
        m_loops.Pop();
    }

    private void Return(ReturnStatement result)
    {
        if (result.Argument is null)
        {
            Exit(0);
            return;
        }

        if (result.Argument is not Literal literal || Constant(literal) is not { IsInteger: true } code)
            throw Error(result, "'return' only takes an integer literal, which becomes the exit code.");

        Exit(code.AsInteger());
    }

    private Operand Evaluate(IExpression expression)
    {
        switch (expression)
        {
            case Literal literal:
                return Load(Constant(literal), literal.Value.ValueKind is JsonValueKind.True or JsonValueKind.False
                    ? Kind.Boolean
                    : null);
            case Identifier id:
            {
                var variable = Lookup(id);
                return Temporary(variable.Slot, variable.Kind);
            }
            case BinaryExpression binary when IsComparison(binary.Operator):
            case LogicalExpression { Operator: "&&" or "||" }:
            case UnaryExpression { Operator: "!" }:
                return Boolean(expression);
            case BinaryExpression binary:
                return Arithmetic(binary, binary.Operator, Evaluate(binary.Left), Evaluate(binary.Right));
            case UnaryExpression unary:
                return Unary(unary);
            case UpdateExpression update:
                return Update(update);
            case AssignmentExpression assignment:
                return Assign(assignment);
            default:
                throw Error(expression, $"{expression.Type} is not supported.");
        }
    }

    private Operand Unary(UnaryExpression unary)
    {
        if (unary is { Operator: "-", Argument: Literal literal })
        {
            var constant = Constant(literal);
            if (constant.IsInteger)
                return Load(VMValue.FromInteger(-constant.AsInteger()));
            if (constant.IsFloat)
                return Load(VMValue.FromFloat(-constant.AsFloat()));
        }

        var value = Evaluate(unary.Argument);
        switch (unary.Operator)
        {
            case "+" when IsNumber(value.Kind):
                return value;
            case "-" when IsNumber(value.Kind):
                var zero = Load(Zero(value.Kind));
                Emit(value.Kind == Kind.Float ? OpCodes.SubF : OpCodes.Sub, Slot(zero.Slot), Slot(value.Slot));
                return new Operand(zero.Slot, value.Kind);
            case "~" when value.Kind == Kind.Integer:
                Emit(OpCodes.Not, Slot(value.Slot));
                return new Operand(value.Slot, value.Kind);
            default:
                throw Error(unary, $"'{unary.Operator}' is not supported for {value.Kind}.");
        }
    }

    // The result overwrites the left operand, which must therefore be a temporary.
    private Operand Arithmetic(INode node, string op, Operand left, Operand right)
    {
        (left, right) = Promote(node, left, right);

        var code = (op, left.Kind, right.Kind) switch
        {
            ("+", Kind.Integer, Kind.Integer) => OpCodes.Add,
            ("-", Kind.Integer, Kind.Integer) => OpCodes.Sub,
            ("*", Kind.Integer, Kind.Integer) => OpCodes.Mul,
            ("%", Kind.Integer, Kind.Integer) => OpCodes.Mod,
            ("&", Kind.Integer, Kind.Integer) => OpCodes.And,
            ("|", Kind.Integer, Kind.Integer) => OpCodes.Or,
            ("^", Kind.Integer, Kind.Integer) => OpCodes.Xor,
            ("<<", Kind.Integer, Kind.Integer) => OpCodes.ShlMem,
            (">>", Kind.Integer, Kind.Integer) => OpCodes.ShrMem,
            ("+", Kind.Float, Kind.Float) => OpCodes.AddF,
            ("-", Kind.Float, Kind.Float) => OpCodes.SubF,
            ("*", Kind.Float, Kind.Float) => OpCodes.MulF,
            ("/", Kind.Float, Kind.Float) => OpCodes.DivF,
            ("/", Kind.Integer, Kind.Integer) => throw Error(node,
                "Integer division is not supported because it would drop the remainder; write a float such as 10.0."),
            (">>>", _, _) => throw Error(node, "'>>>' is not supported because integers are unbounded and have no highest bit."),
            _ => throw Error(node, $"'{op}' is not supported between {left.Kind} and {right.Kind}.")
        };

        Emit(code, Slot(left.Slot), Slot(right.Slot));
        return new Operand(left.Slot, left.Kind);
    }

    private Operand Update(UpdateExpression update)
    {
        var variable = Writable(update.Argument);
        if (!IsNumber(variable.Kind))
            throw Error(update, $"'{update.Operator}' needs a number.");

        var increment = update.Operator == "++";
        var code = variable.Kind == Kind.Float
            ? increment ? OpCodes.IncF : OpCodes.DecF
            : increment ? OpCodes.Inc : OpCodes.Dec;

        if (update.Prefix)
        {
            Emit(code, Slot(variable.Slot));
            return Temporary(variable.Slot, variable.Kind);
        }

        var previous = Temporary(variable.Slot, variable.Kind);
        Emit(code, Slot(variable.Slot));
        return previous;
    }

    private Operand Assign(AssignmentExpression assignment)
    {
        var variable = Writable(assignment.Left);

        Operand value;
        if (assignment.Operator == "=")
        {
            value = Evaluate(assignment.Right);
        }
        else
        {
            var current = Temporary(variable.Slot, variable.Kind);
            value = Arithmetic(assignment, assignment.Operator[..^1], current, Evaluate(assignment.Right));
        }

        if (variable.Kind == Kind.Float && value is { Kind: Kind.Integer, Literal: not null })
            value = ToFloat(assignment, value);

        if (value.Kind != variable.Kind)
            throw Error(assignment, $"A {variable.Kind} variable cannot take a {value.Kind}.");

        Copy(variable.Slot, value.Slot);
        return Temporary(variable.Slot, variable.Kind);
    }

    private Operand Boolean(IExpression expression)
    {
        var result = Load(VMValue.FromInteger(0), Kind.Boolean);
        var end = NewLabel();

        Condition(expression, false, end, requireBoolean: expression is LogicalExpression);
        Emit(OpCodes.Load, Slot(result.Slot), ConstantArgument(VMValue.FromInteger(1)));
        Mark(end);

        return new Operand(result.Slot, Kind.Boolean);
    }

    /// <summary>Emits a jump to <paramref name="target" /> taken when the expression is <paramref name="jumpWhen" />.</summary>
    private void Condition(IExpression expression, bool jumpWhen, Label target, bool requireBoolean = false)
    {
        switch (expression)
        {
            case LogicalExpression { Operator: "&&" or "||" } logical:
                // "a || b" is true as soon as one side is; "a && b" is false as soon as one side is.
                if (jumpWhen == (logical.Operator == "||"))
                {
                    Condition(logical.Left, jumpWhen, target, requireBoolean);
                    Condition(logical.Right, jumpWhen, target, requireBoolean);
                }
                else
                {
                    var skip = NewLabel();
                    Condition(logical.Left, !jumpWhen, skip, requireBoolean);
                    Condition(logical.Right, jumpWhen, target, requireBoolean);
                    Mark(skip);
                }

                break;
            case UnaryExpression { Operator: "!" } not:
                Condition(not.Argument, !jumpWhen, target);
                break;
            case BinaryExpression binary when IsComparison(binary.Operator):
                Compare(binary, jumpWhen, target);
                break;
            default:
            {
                var value = Evaluate(expression);
                // JavaScript returns one of the operands from && and ||, which is only a boolean if both are.
                if (value.Kind == Kind.String || (requireBoolean && value.Kind != Kind.Boolean))
                    throw Error(expression, $"A {value.Kind} cannot be used as a condition here.");

                var zero = Load(Zero(value.Kind), value.Kind);
                Emit(OpCodes.Cmp, Slot(value.Slot), Slot(zero.Slot));
                Jump(jumpWhen ? OpCodes.Jnq : OpCodes.Jeq, target);
                break;
            }
        }
    }

    private void Compare(BinaryExpression binary, bool jumpWhen, Label target)
    {
        var (left, right) = Promote(binary, Evaluate(binary.Left), Evaluate(binary.Right));
        var equality = binary.Operator is "==" or "===" or "!=" or "!==";

        if (left.Kind != right.Kind || left.Kind == Kind.String || (left.Kind == Kind.Boolean && !equality))
            throw Error(binary, $"'{binary.Operator}' is not supported between {left.Kind} and {right.Kind}.");

        var (whenTrue, whenFalse) = binary.Operator switch
        {
            "==" or "===" => (OpCodes.Jeq, OpCodes.Jnq),
            "!=" or "!==" => (OpCodes.Jnq, OpCodes.Jeq),
            "<" => (OpCodes.Jls, OpCodes.Jge),
            "<=" => (OpCodes.Jle, OpCodes.Jgr),
            ">" => (OpCodes.Jgr, OpCodes.Jle),
            _ => (OpCodes.Jge, OpCodes.Jls)
        };

        Emit(OpCodes.Cmp, Slot(left.Slot), Slot(right.Slot));
        Jump(jumpWhen ? whenTrue : whenFalse, target);
    }

    private (Operand, Operand) Promote(INode node, Operand left, Operand right)
    {
        if (left.Kind == Kind.Float && right is { Kind: Kind.Integer, Literal: not null })
            right = ToFloat(node, right);
        else if (right.Kind == Kind.Float && left is { Kind: Kind.Integer, Literal: not null })
            left = ToFloat(node, left);

        return (left, right);
    }

    private Operand ToFloat(INode node, Operand literal)
    {
        var integer = literal.Literal!.Value.AsInteger();
        if (BigInteger.Abs(integer) > (BigInteger)decimal.MaxValue)
            throw Error(node, $"The number {integer} is out of range for a decimal.");

        var value = VMValue.FromFloat((decimal)integer);
        Emit(OpCodes.Load, Slot(literal.Slot), ConstantArgument(value));
        return new Operand(literal.Slot, Kind.Float, value);
    }

    private VMValue Constant(Literal literal)
    {
        switch (literal.Value.ValueKind)
        {
            case JsonValueKind.True:
                return VMValue.FromInteger(1);
            case JsonValueKind.False:
                return VMValue.FromInteger(0);
        }

        if (literal.Raw[0] is '"' or '\'')
            return VMValue.FromString(literal.Value.GetString()!);

        // The raw text is the only way to tell 10 from 10.0.
        var raw = literal.Raw.Replace("_", "");
        if (literal.Regex is not null || !(char.IsAsciiDigit(raw[0]) || raw[0] == '.') ||
            (raw.Length > 1 && raw[0] == '0' && char.IsAsciiLetterOrDigit(raw[1]) && raw[1] is not ('e' or 'E' or 'n')))
            throw Error(literal, $"The literal {literal.Raw} is not supported; use decimal numbers, strings or booleans.");

        if (!raw.Contains('.') && !raw.Contains('e') && !raw.Contains('E'))
            return VMValue.FromInteger(BigInteger.Parse(raw.TrimEnd('n'), CultureInfo.InvariantCulture));

        if (!decimal.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
            throw Error(literal, $"The number {literal.Raw} is out of range.");

        return VMValue.FromFloat(number);
    }

    private Operand Load(VMValue value, Kind? kind = null)
    {
        var slot = m_nextSlot++;
        Emit(OpCodes.Load, Slot(slot), ConstantArgument(value));

        return new Operand(slot, kind ?? value.Kind switch
        {
            VMValueKind.Integer => Kind.Integer,
            VMValueKind.Float => Kind.Float,
            _ => Kind.String
        }, value);
    }

    private Operand Temporary(int source, Kind kind)
    {
        var slot = m_nextSlot++;
        Copy(slot, source);
        return new Operand(slot, kind);
    }

    private void Copy(int destination, int source) => Emit(OpCodes.Load, Slot(destination), Slot(source));

    private void Exit(BigInteger code) => Emit(OpCodes.Exit, ConstantArgument(VMValue.FromInteger(code)));

    private void Emit(OpCodes code, params ScriptInstructionArgument[] args) => m_code.Emit(code, args);

    private static ScriptInstructionArgument Slot(int slot) => new(slot, InstructionArgumentType.MemoryAddress);

    private ScriptInstructionArgument ConstantArgument(VMValue value)
    {
        var key = (value.Kind, value.ToString());
        if (!m_constants.TryGetValue(key, out var index))
            m_constants[key] = index = m_script.AddConstant(value);

        return new ScriptInstructionArgument(index, InstructionArgumentType.Constant);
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

    // Names are registered on entry so that a use before "let" cannot silently reach an outer variable.
    private void EnterScope(IEnumerable<INode> statements)
    {
        var scope = new Dictionary<string, Variable>();
        foreach (var declaration in statements.OfType<VariableDeclaration>())
        foreach (var declarator in declaration.Declarations)
            if (declarator.Id is Identifier id)
                scope[id.Name] = new Variable();

        m_scopes.Add(scope);
    }

    private void LeaveScope() => m_scopes.RemoveAt(m_scopes.Count - 1);

    private Variable? Find(string name)
    {
        for (var i = m_scopes.Count - 1; i >= 0; i--)
            if (m_scopes[i].TryGetValue(name, out var variable))
                return variable;

        return null;
    }

    private Variable Lookup(Identifier id) => Find(id.Name) is { IsDeclared: true } variable
        ? variable
        : throw Error(id, $"'{id.Name}' is not declared at this point.");

    private Variable Writable(INode target)
    {
        if (target is not Identifier id)
            throw Error(target, "Only variables can be assigned.");

        var variable = Lookup(id);
        return variable.IsConstant ? throw Error(target, $"'{id.Name}' is a constant.") : variable;
    }

    private static bool IsNumber(Kind kind) => kind is Kind.Integer or Kind.Float;

    private static bool IsComparison(string op) => op is "==" or "===" or "!=" or "!==" or "<" or "<=" or ">" or ">=";

    private static VMValue Zero(Kind kind) => kind == Kind.Float ? VMValue.FromFloat(0m) : VMValue.FromInteger(0);

    private ScriptCompileException Error(INode node, string message)
    {
        var before = m_source.AsSpan(0, Math.Clamp(node.Start, 0, m_source.Length));
        var line = before.Count('\n') + 1;
        var column = before.Length - before.LastIndexOf('\n');
        return new ScriptCompileException(message, line, column);
    }
}
