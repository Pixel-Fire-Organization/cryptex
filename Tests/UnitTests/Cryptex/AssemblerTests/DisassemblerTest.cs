using System.Numerics;
using Cryptex.Test.LoadersTest;
using Cryptex.VM.Assembler;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Hooks;

namespace Cryptex.Test.AssemblerTests;

public sealed class DisassemblerTest
{
    public static TheoryData<OpCodes> BuiltOpCodes() => OpCodeTableTest.BuiltOpCodes();

    // A constant compared by kind and text, because 1.5 and 1.50 are equal.
    private static string Describe(Script script) => string.Join("\n", script.Hooks) + script.EntryPoint + string.Join("\n",
        script.Chunks.SelectMany((chunk, i) => chunk.Instructions.Select(instruction =>
            $"{i} {instruction.Code} {string.Join(",", instruction.Args.Select(a => a.Type is InstructionArgumentType.Constant ? Constant(script, a.Value) : $"{a.Type} {a.Value}"))}")));

    private static string Constant(Script script, int index)
    {
        var value = ScriptComposer.FromExisting(script).GetConstant(index);
        return $"{value.Kind} {value}";
    }

    private static string AssertSurvives(Script script)
    {
        var text = ScriptDisassembler.Disassemble(script);
        var again = AssemblerTest.Assemble(text);

        Assert.Equal(Describe(script), Describe(again));
        // The names of slots are comments, so they are lost.
        Assert.Equal(string.Join("\n", text.Split('\n').Where(line => !line.StartsWith("    ; $"))), ScriptDisassembler.Disassemble(again));
        return text;
    }

    [Theory]
    [MemberData(nameof(BuiltOpCodes))]
    public void EveryOpCode_IsPrintedAndAssembledAgain(OpCodes code)
    {
        var operandLists = OpCodeTableTest.ValidOperandLists(code).ToArray();
        // A jump needs a comparison before it, which this simple script does not have.
        if (operandLists.Length == 0)
            operandLists = [[Args.Label(1)]];

        foreach (var operands in operandLists)
        {
            var instruction = new ScriptInstruction(code, operands);
            var isConditionalJump = code is OpCodes.Jeq or OpCodes.Jnq or OpCodes.Jls or OpCodes.Jgr or OpCodes.Jge or OpCodes.Jle;
            ScriptInstruction[] instructions = isConditionalJump
                ? [new ScriptInstruction(OpCodes.Cmp, [Args.Mem(0), Args.Mem(0)]), instruction]
                : [instruction];
            if (isConditionalJump)
                instructions[1] = new ScriptInstruction(code, [Args.Label(0)]);

            var script = new Script("table", [Args.Chunk("main", instructions.Append(new ScriptInstruction(OpCodes.Exit, [Args.Const(0)])).ToArray()), Args.Chunk("other", [])],
                [OpCodeTableTest.ConstantFor(code)]) { Hooks = [new HookSignature("Test::Hook", [])] };

            Assert.Contains("    " + code.ToString().ToLowerInvariant(), AssertSurvives(script));
        }
    }

    [Fact]
    public void Text_IsReadable()
    {
        const string SOURCE = """
            .hook Player::Heal(int) -> int
            .entry start

            .chunk start
                load $0, 0
                load $1, 1.50
            loop:
                call $2, "heal once"
                inc $0
                cmp $0, $1
                jls loop
                ret

            .chunk "heal once"
                load $0, "a\n\u200E\\"
                arg $0
                exec $1, Player::Heal
                ret

            """;

        Assert.Equal(SOURCE.ReplaceLineEndings("\n"), ScriptDisassembler.Disassemble(AssemblerTest.Assemble(SOURCE)));
    }

    [Fact]
    public void Constants_KeepKindAndText()
    {
        VMValue[] constants =
        [
            VMValue.FromInteger(BigInteger.Pow(-7, 300)), VMValue.FromFloat(5), VMValue.FromFloat(5.0m), VMValue.FromFloat(-0.10m),
            VMValue.FromFloat(decimal.MaxValue), VMValue.FromFloat(decimal.MinValue), VMValue.Undefined, VMValue.FromString("empty"),
            VMValue.FromString(""), VMValue.FromString("5"),
            // Every character, with halves of pairs in a wrong order at the end.
            VMValue.FromString(string.Concat(Enumerable.Range(0, 0x10000).Select(c => (char)c)) + "\udc00\ud800\ud83d\ude00\ud800")
        ];
        AssertSurvives(Args.Build("constants", constants,
            [.. constants.Select((_, i) => new ScriptInstruction(OpCodes.Load, [Args.Mem(i), Args.Const(i)]))]));
    }

    [Fact]
    public void InvisibleCharacters_AreEscaped()
    {
        var text = AssertSurvives(Args.Build("text", [VMValue.FromString("a\u202Eb\u2028c\u0085d\ud800")], new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)])));

        Assert.Contains("\"a\\u202Eb\\u2028c\\u0085d\\uD800\"", text);
    }

    [Fact]
    public void DamagedNames_DoNotHarm()
    {
        // Nothing checks debug data. A name with a line break must not add a line to the script.
        var debugData = new ChunkDebugData
        {
            Labels = [new DebugName(0, "a\nexit 1"), new DebugName(0, "b"), new DebugName(1, "b"), new DebugName(-1, "c"), new DebugName(99, "d"), new DebugName(1, "label1"), new DebugName(2, "")],
            Variables = [new DebugName(0, "x\nexit 1"), new DebugName(-5, "y")]
        };
        var script = new Script("names",
        [
            Args.Chunk("main", [new ScriptInstruction(OpCodes.JErr, [Args.Label(1)]), new ScriptInstruction(OpCodes.JErr, [Args.Label(2)])], debugData),
            Args.Chunk("a\n.entry b", []), Args.Chunk("", [])
        ]);

        var text = AssertSurvives(script.Validated());
        Assert.Contains("\"a\\nexit 1\":", text);
        Assert.Contains("; $0 is \"x\\nexit 1\"", text);
    }

    [Fact]
    public void ReleaseScript_GetsNewNames()
    {
        var script = AssemblerTest.Assemble(".chunk main\njmp end\nend: call $0, chunk0\nret\n.chunk chunk0\nret");
        script.Chunks[0].ChunkName = null;
        script.Chunks[0].DebugData = null;

        var text = AssertSurvives(script.Validated());
        Assert.StartsWith(".entry chunk0_\n\n.chunk chunk0_\n    jmp label1\nlabel1:\n    call $0, chunk0\n", text);
    }

    [Fact]
    public void InvalidScript_IsRefused()
        => Assert.Throws<ArgumentException>(() => ScriptDisassembler.Disassemble(new Script("empty", [])));

    [Fact]
    public void SourceFile_IsSavedLoadedAndRun()
    {
        const string SOURCE = """
            ; Adds up an array, then writes the sum as text.
            .chunk main
                arrcreate $0, 5
                load $1, 0
            fill:
                call $2, square
                arrset $1, $0, $1
                inc $1
                arrlen $3, $0
                cmp $1, $3
                jls fill
                arg $0
                call $4, sum
                numstr $5, $4
                load $6, "sum: "
                strappend $6, $5
                exit 7
                ret

            .chunk square
                load $0, 1
                res $0
                ret

            .chunk sum
                load $1, 0          ; index
                load $2, 0
                arrlen $3, $0
            next:
                arraccess $4, $0, $1
                add $2, $4
                inc $1
                cmp $1, $3
                jls next
                res $2
                ret
            """;
        var folder = Directory.CreateTempSubdirectory("cryptex");
        try
        {
            var sourcePath = Path.Combine(folder.FullName, "sum.casm");
            var scriptPath = Path.Combine(folder.FullName, "sum.crx");
            File.WriteAllText(sourcePath, SOURCE);

            File.WriteAllBytes(scriptPath, ScriptLoader.Save(AssemblerTest.Assemble(File.ReadAllText(sourcePath))));
            var script = ScriptLoader.LoadAndValidate(File.ReadAllBytes(scriptPath), out var result, FileBytes.AllowDebug);

            Assert.True(result.IsValid);
            var executor = new Executor(script!);
            Assert.True(executor.ExecuteScript());
            Assert.Equal(7, executor.GetExitCode());
            Assert.Equal(VMValue.FromString("sum: 10"), executor.GetValueInMemory(6));
            AssertSurvives(script!);
        }
        finally
        {
            folder.Delete(true);
        }
    }
}

file static class ScriptExtensions
{
    internal static Script Validated(this Script script)
    {
        Assert.True(VM.Execution.Scripts.Validation.ScriptValidator.Validate(script).IsValid);
        return script;
    }
}
