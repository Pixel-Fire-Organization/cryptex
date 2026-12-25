using System.Numerics;
using Cryptex.VM.Assembler;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Hooks;

namespace Cryptex.Test.AssemblerTests;

public sealed class AssemblerTest
{
    internal static Script Assemble(string source)
    {
        var done = ScriptAssembler.TryAssemble(source, out var script, out var errors);
        Assert.True(done, string.Join("\n", errors));
        Assert.Empty(errors);
        return script!;
    }

    // Lines inside of a chunk, so the first one is line 2.
    private static string[] Errors(string lines) => FileErrors($".chunk main\n{lines}\nret");

    private static string[] FileErrors(string source)
    {
        Assert.False(ScriptAssembler.TryAssemble(source, out var script, out var errors));
        Assert.Null(script);
        return [.. errors.Select(e => e.ToString())];
    }

    private static VMValue Load(string constant)
    {
        var executor = new Executor(Assemble($".chunk main\nload $0, {constant}\nret"));
        Assert.True(executor.ExecuteScript());
        return executor.GetValueInMemory(0);
    }

    private const string EXAMPLE = """
        .hook Player::Heal(int) -> int

        .chunk main
            load $0, 0          ; counter
            load $1, 3          ; limit
        loop:
            call $2, heal_once
            inc $0
            cmp $0, $1
            jls loop
            ret

        .chunk heal_once
            load $0, 25
            arg $0
            exec $1, Player::Heal
            res $1
            ret
        """;

    private sealed class HealHook : Hook<long, long>
    {
        private long m_health;

        internal HealHook() : base("Player::Heal")
        {
        }

        protected override long Execute(long argument1, CancellationToken cancellationToken) => m_health += argument1;
    }

    [Fact]
    public void ExampleOfTheDocumentation_Runs()
    {
        var script = Assemble(EXAMPLE);

        var jump = script.Chunks[0].Instructions[5];
        Assert.Equal((OpCodes.Jls, 2), (jump.Code, jump.Args[0].Value));

        var executor = new Executor(script);
        Assert.Empty(executor.Attach(new HookRegistry().Register(new HealHook())));
        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(75), executor.GetValueInMemory(2));
    }

    [Theory]
    [InlineData("5", "5", VMValueKind.Integer)]
    [InlineData("-7", "-7", VMValueKind.Integer)]
    [InlineData("+7", "7", VMValueKind.Integer)]
    [InlineData("1.50", "1.50", VMValueKind.Float)]
    [InlineData("-0.5", "-0.5", VMValueKind.Float)]
    [InlineData("5.", "5", VMValueKind.Float)]
    [InlineData("-79228162514264337593543950335.", "-79228162514264337593543950335", VMValueKind.Float)]
    [InlineData("\"\"", "", VMValueKind.String)]
    [InlineData("\"a ; b, $c\"  ; comment", "a ; b, $c", VMValueKind.String)]
    [InlineData("\"\\\"\\\\\\n\\r\\t\\0\\u00e9\\uD83D\\uDE00é\"", "\"\\\n\r\t\0é😀é", VMValueKind.String)]
    [InlineData("empty", "", VMValueKind.Undefined)]
    public void Constants_AreRead(string text, string expected, VMValueKind kind)
    {
        var value = Load(text);

        Assert.Equal((kind, expected), (value.Kind, value.ToString()));
    }

    [Fact]
    public void LargeInteger_IsRead() => Assert.Equal(VMValue.FromInteger(BigInteger.Pow(10, 100)), Load("1" + new string('0', 100)));

    [Fact]
    public void EqualConstants_ShareAnEntry()
    {
        // The two floats are equal, but print differently.
        var script = Assemble(".chunk main\nload $0, 1\nload $1, 1\nload $2, 1.0\nload $3, 1.00\nload $4, \"1\"\nload $5, \"1\"\nret");

        Assert.Equal([0, 0, 1, 2, 3, 3], script.Chunks[0].Instructions[..6].Select(i => i.Args[1].Value));
    }

    [Fact]
    public void Layout_IsFree()
    {
        var script = Assemble("\t.chunk   main ; x\r\n\r\n a: b:LOAD $0 ,1\r\n ; only a comment\r\n\"c d\" : Cmp $0,$0\n\tjeq \"c d\"\rjeRR a\nret;x");

        Assert.Equal([OpCodes.Load, OpCodes.Cmp, OpCodes.Jeq, OpCodes.JErr, OpCodes.Ret], script.Chunks[0].Instructions.Select(i => i.Code));
        Assert.Equal([1, 0], script.Chunks[0].Instructions[2..4].Select(i => i.Args[0].Value));
        Assert.Equal([new DebugName(0, "a"), new DebugName(0, "b"), new DebugName(1, "c d")],
            script.Chunks[0].DebugData!.Labels.OrderBy(l => l.Name));
        Assert.Equal([new SourcePosition(0, 3, 7), new SourcePosition(1, 5, 9), new SourcePosition(2, 6, 2), new SourcePosition(3, 7, 1), new SourcePosition(4, 8, 1)],
            script.Chunks[0].DebugData!.Positions);
    }

    [Fact]
    public void Entry_NamesTheFirstChunk()
    {
        Assert.Equal(1, Assemble(".entry start\n.chunk main\nret\n.chunk start\nret").EntryPoint);
        Assert.Equal(1, Assemble(".chunk other\nret\n.chunk main\nret").EntryPoint);
        Assert.Equal(0, Assemble(".chunk \"a b\"\nret\n.entry \"a b\"").EntryPoint);

        Assert.Equal(["(1,8): There is no chunk 'x'."], FileErrors(".entry x\n.chunk main\nret"));
        Assert.Equal(["(4,1): The entry point is already set."], FileErrors(".entry main\n.chunk main\nret\n.entry main"));
        Assert.Equal([": There is no chunk 'main'. Add one, or name another start with .entry."], FileErrors(".chunk x\nret"));
        Assert.Equal([": There is no chunk 'main'. Add one, or name another start with .entry."], FileErrors(""));
    }

    [Fact]
    public void Labels_BelongToTheirChunk()
    {
        var script = Assemble(".chunk main\njmp end\nend: ret\n.chunk other\ninc $0\nnop 1\nend: ret\njmp end\nret");
        Assert.Equal([1, 2], [script.Chunks[0].Instructions[0].Args[0].Value, script.Chunks[1].Instructions[3].Args[0].Value]);

        Assert.Equal(["(2,5): There is no label 'end' in this chunk."], FileErrors(".chunk main\njmp end\nret\n.chunk other\nend: ret"));
        Assert.Equal(["(3,1): The chunk already has the label 'a'."], Errors("a: inc $0\na: inc $0"));
        Assert.Equal(["(3,1): No instruction follows the label 'a'."], FileErrors(".chunk main\nret\na:"));
        Assert.Equal(["(1,1): A label must be inside a chunk."], FileErrors("a:\n.chunk main\nret"));
        Assert.Equal(["(2,10): There is no chunk 'a'."], Errors("call $0, a\na: inc $0"));
    }

    [Theory]
    [InlineData("foo $0", "(2,1): There is no instruction 'foo'.")]
    [InlineData("__last", "(2,1): There is no instruction '__last'.")]
    [InlineData("42", "(2,1): Expected an instruction, not '42'.")]
    [InlineData("inc $", "(2,5): A slot needs a number after '$'.")]
    [InlineData("inc $99999999999", "(2,5): The slot '$99999999999' is too large.")]
    [InlineData("inc $0 $1", "(2,8): Expected the end of the line, not '$1'.")]
    [InlineData("cmp $0,", "(2,8): Expected an operand, not the end of the line.")]
    [InlineData("cmp , $0", "(2,5): Expected an operand, not ','.")]
    [InlineData("  load $0, x", "(2,12): Expected an operand, not 'x'.")]
    [InlineData("load $0, 1e3", "(2,10): '1e3' is not a number, or too large for a float.")]
    [InlineData("load $0, -", "(2,10): '-' is not a number, or too large for a float.")]
    [InlineData("load $0, 1..", "(2,10): '1..' is not a number, or too large for a float.")]
    [InlineData("load $0, 1.5.", "(2,10): '1.5.' is not a number, or too large for a float.")]
    [InlineData("load $0, 99999999999999999999999999999.", "(2,10): '99999999999999999999999999999.' is not a number, or too large for a float.")]
    [InlineData("load $0, \"a", "(2,10): The string has no end.")]
    [InlineData("load $0, \"a\\\"", "(2,10): The string has no end.")]
    [InlineData("load $0, \"a\\q\"", "(2,12): The escape is not one of \\\" \\\\ \\n \\r \\t \\0 \\uXXXX.")]
    [InlineData("load $0, \"\\u12g4\"", "(2,11): The escape is not one of \\\" \\\\ \\n \\r \\t \\0 \\uXXXX.")]
    [InlineData("load $0, \"\\u12", "(2,11): The escape is not one of \\\" \\\\ \\n \\r \\t \\0 \\uXXXX.")]
    [InlineData("load $0, #1", "(2,10): The character \"#\" is not expected here.")]
    [InlineData("exec $0, A::B", "(2,10): The hook 'A::B' is not declared. Declare it with .hook before it is used.")]
    [InlineData(".foo", "(2,1): '.foo' is not one of .chunk, .entry and .hook.")]
    [InlineData(".chunk", "(2,7): Expected the name of a chunk, not the end of the line.")]
    [InlineData(".hook A::B(object)", "(2,7): Expected the signature of a hook, such as Player::Heal(int) -> int.")]
    [InlineData(".hook", "(2,6): Expected the signature of a hook, such as Player::Heal(int) -> int.")]
    public void Mistakes_AreReportedWithTheirPlace(string line, string expected) => Assert.Equal([expected], Errors(line));

    [Fact]
    public void ProblemsOfTheValidator_GetThePlaceOfTheInstruction()
    {
        Assert.StartsWith("(3,3): ", Assert.Single(Errors("\n  inc 5")));
        Assert.StartsWith("(2,1): ", Assert.Single(Errors("inc $0, $0")));
        Assert.StartsWith("(2,1): ", Assert.Single(Errors("inc $70000")));
        Assert.StartsWith("(2,1): ", Assert.Single(Errors("term")));
        Assert.StartsWith("(3,1): ", Assert.Single(FileErrors(".chunk main\ninc $0\ndec $0")));
        Assert.Single(FileErrors(".chunk main"));
    }

    [Fact]
    public void AllErrors_AreReportedInOrder()
    {
        var errors = FileErrors(".hook A::B()\n.hook A::B(int)\ninc $0\n.chunk main\njmp x\nfoo\nret\n.chunk main\nbar");

        Assert.Equal(
        [
            "(2,7): The hook A::B is already declared.",
            "(3,1): An instruction must be inside a chunk. Start one with .chunk main.",
            "(5,5): There is no label 'x' in this chunk.",
            "(6,1): There is no instruction 'foo'.",
            "(8,8): There is already a chunk 'main'.",
            "(9,1): There is no instruction 'bar'."
        ], errors);
    }

    [Fact]
    public void Limits_ApplyToTheSource()
    {
        var limits = new ExecutorLimits { HighestSlot = 5, MaxIntegerSize = 16 };

        Assert.False(ScriptAssembler.TryAssemble(".chunk main\ninc $6\nret", out _, out _, limits: limits));
        Assert.False(ScriptAssembler.TryAssemble($".chunk main\nload $0, {new string('9', 5_000_000)}\nret", out _, out var errors, limits: limits));
        Assert.Equal("(2,10): The integer is larger than the limit of the host.", Assert.Single(errors).ToString());
    }

    [Fact]
    public void RuntimeError_NamesTheLine()
    {
        var executor = new Executor(Assemble(".chunk main\n\n  inc $0\n  ret"));

        Assert.False(executor.ExecuteScript());
        Assert.Equal(new SourcePosition(0, 3, 3), executor.LastError!.Source);
    }

    [Fact]
    public void DamagedText_NeverThrows()
    {
        var random = new Random(1);
        const string CHARACTERS = "$\"\\,:;.-+ \n\t\0u0e1amé";
        for (var i = 0; i < 20_000; i++)
        {
            var text = EXAMPLE.ToCharArray().ToList();
            for (var j = random.Next(1, 6); j > 0; j--)
            {
                var position = random.Next(text.Count);
                if (random.Next(2) == 0)
                    text.RemoveAt(position);
                else
                    text.Insert(position, CHARACTERS[random.Next(CHARACTERS.Length)]);
            }

            var done = ScriptAssembler.TryAssemble(string.Concat(text), out _, out var errors);
            Assert.Equal(done, errors.Count == 0);
            Assert.All(errors, e => Assert.InRange(e.Line, 0, 40));
        }
    }
}
