using System.Globalization;
using System.Numerics;
using Cryptex.Compiler.Tree;
using Cryptex.VM.Execution;

namespace Cryptex.Compiler.Tests;

/// <summary>
///     A tiny language with one command on each line, which has as little in common with JavaScript as possible: no
///     declarations, no blocks with their own variables, and operators in front. It shows that the shared form does
///     not depend on JavaScript.
/// </summary>
/// <remarks>
///     <c>set x = e</c>, <c>show e</c>, <c>stop 3</c>, <c>repeat 5</c>, <c>when e</c>, <c>leave</c> and <c>end</c>.
///     An expression is a number, a "word", a name, or <c>+ e e</c> with one of <c>+ - * / &lt; =</c>.
/// </remarks>
internal sealed class StepLanguage
{
    private readonly Dictionary<string, Variable> m_variables = [];
    private readonly Stack<(string[] Words, CodeLocation Location, List<Statement> Body)> m_open = new();
    private readonly Queue<string> m_words = new();
    private CodeLocation m_location;

    internal static Program Read(string source)
    {
        var reader = new StepLanguage();
        reader.m_open.Push(([], default, []));
        var number = 0;
        foreach (var line in source.ReplaceLineEndings("\n").Split('\n'))
        {
            reader.m_location = new CodeLocation(++number, 1);
            reader.ReadLine(line.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        return new Program("steps", [new Function("start") { Body = reader.m_open.Pop().Body }]);
    }

    private void ReadLine(string[] words)
    {
        m_words.Clear();
        foreach (var word in words.Skip(1))
            m_words.Enqueue(word);

        switch (words.FirstOrDefault())
        {
            case "set":
                var variable = VariableOf(m_words.Dequeue());
                m_words.Dequeue();
                Add(new Evaluate(m_location, new Assignment(m_location, variable, ReadExpression())));
                break;
            case "show":
                Add(new Print(m_location, ReadExpression()));
                break;
            case "stop":
                Add(new Exit(m_location, BigInteger.Parse(m_words.Dequeue())));
                break;
            case "leave":
                Add(new Break(m_location));
                break;
            case "repeat" or "when":
                m_open.Push((words, m_location, []));
                break;
            case "end":
                Close();
                break;
        }
    }

    private void Close()
    {
        var (words, location, statements) = m_open.Pop();
        var body = new Block(location, statements);
        foreach (var word in words.Skip(1))
            m_words.Enqueue(word);

        if (words[0] == "when")
        {
            Add(new If(location, ReadExpression(), body, null));
            return;
        }

        // The counter is not in the source, so it has no name.
        var counter = new Variable(null);
        Add(new Evaluate(location, new Assignment(location, counter, ReadExpression())));
        Add(new Loop(location,
            new Comparison(location, ComparisonOperator.Greater, ">", new VariableValue(location, counter), Integer(0)), body,
            new Evaluate(location, new Step(location, counter, false, true, "--"))));
    }

    private Expression ReadExpression()
    {
        var word = m_words.Dequeue();
        return word switch
        {
            "+" => Calculate(BinaryOperator.Add, word),
            "-" => Calculate(BinaryOperator.Subtract, word),
            "*" => Calculate(BinaryOperator.Multiply, word),
            "/" => Calculate(BinaryOperator.Divide, word),
            "<" => new Comparison(m_location, ComparisonOperator.Less, word, ReadExpression(), ReadExpression()),
            "=" => new Comparison(m_location, ComparisonOperator.Equal, word, ReadExpression(), ReadExpression()),
            _ when word[0] == '"' => new Constant(m_location, VMValue.FromString(word.Trim('"')), ValueKind.String),
            _ when !char.IsAsciiDigit(word[0]) => new VariableValue(m_location, VariableOf(word)),
            _ when word.Contains('.') => new Constant(m_location, VMValue.FromFloat(decimal.Parse(word, CultureInfo.InvariantCulture)), ValueKind.Float),
            _ => Integer(BigInteger.Parse(word))
        };
    }

    private Binary Calculate(BinaryOperator op, string symbol) => new(m_location, op, symbol, ReadExpression(), ReadExpression());

    private Constant Integer(BigInteger value) => new(m_location, VMValue.FromInteger(value), ValueKind.Integer);

    private Variable VariableOf(string name)
    {
        if (!m_variables.TryGetValue(name, out var variable))
            m_variables[name] = variable = new Variable(name);
        return variable;
    }

    private void Add(Statement statement) => m_open.Peek().Body.Add(statement);
}
