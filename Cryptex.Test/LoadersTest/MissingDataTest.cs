using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using MessagePack;

namespace Cryptex.Test.LoadersTest;

public sealed class MissingDataTest
{
    private const string INC = """{"Code":5,"Args":[{"Value":0,"Type":2}]}""";

    private static byte[] File(string script, string constants = "[]") =>
        [.. "CRXB"u8, .. MessagePackSerializer.ConvertFromJson($$"""{"Script":{{script}},"Constants":{{constants}}}""")];

    private static string ScriptJson(string chunks, string name = "\"a\"", string entryPoint = "\"main\"") =>
        $$"""{"VMVersion":1,"ScriptName":{{name}},"EntryPointName":{{entryPoint}},"Chunks":{{chunks}}}""";

    private static string MainChunk(string instructions) => $$"""[{"Instructions":{{instructions}},"ChunkName":"main"}]""";

    [Fact]
    public void Load_CompleteFile_Succeeds() => Assert.NotNull(ScriptLoader.Load(File(ScriptJson(MainChunk($"[{INC}]")))));

    [Theory]
    [InlineData("""{"Code":6,"Args":null}""")]
    [InlineData("""{"Code":5,"Args":[null]}""")]
    [InlineData("""{"Code":6,"Args":[{"Value":0,"Type":2},null]}""")]
    [InlineData("""{"Code":1,"Args":null}""")]
    public void Load_NullOperands_ReportsPosition(string instruction)
    {
        var data = File(ScriptJson(MainChunk($"[{INC},{instruction}]")));

        Assert.Null(ScriptLoader.Load(data));
        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result));
        var error = Assert.Single(result.Errors);
        Assert.Equal(ScriptValidationErrorCode.MissingData, error.Code);
        Assert.Equal("main", error.ChunkName);
        Assert.Equal(1, error.InstructionIndex);
    }

    [Theory]
    [InlineData("""[{"Instructions":[],"ChunkName":"main"},null]""", "\"a\"", "\"main\"")]
    [InlineData("""[{"Instructions":[],"ChunkName":"main"},{"Instructions":[],"ChunkName":null}]""", "\"a\"", "\"main\"")]
    [InlineData("""[{"Instructions":[],"ChunkName":"main"}]""", "null", "\"main\"")]
    [InlineData("""[{"Instructions":[],"ChunkName":"main"}]""", "\"a\"", "null")]
    public void Load_NullChunksAndNames_ReportsMissingData(string chunks, string name, string entryPoint)
    {
        Assert.Null(ScriptLoader.LoadAndValidate(File(ScriptJson(chunks, name, entryPoint)), out var result));
        Assert.Equal(ScriptValidationErrorCode.MissingData, Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData("null", "[]")]
    [InlineData("""{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":null}""", "[]")]
    [InlineData("""{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":[{"Instructions":null,"ChunkName":"main"}]}""", "[]")]
    [InlineData("""{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":[{"Instructions":[],"ChunkName":"main"}]}""", "[null]")]
    [InlineData("""{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":[{"Instructions":[],"ChunkName":"main"}]}""", """[{"Kind":3,"Value":null}]""")]
    [InlineData("""{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":[{"Instructions":[],"ChunkName":"main"}]}""", """[{"Kind":1,"Value":null}]""")]
    public void Load_UnreadableFile_ReportsCouldNotLoad(string script, string constants)
    {
        Assert.Null(ScriptLoader.LoadAndValidate(File(script, constants), out var result));
        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Load_OldFormWithNullChunks_ReportsCouldNotLoad()
    {
        var data = MessagePackSerializer.ConvertFromJson(ScriptJson("null"));

        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result));
        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Validate_ReportsEveryMissingPart()
    {
        var script = new Script("a",
        [
            new ScriptChunk("main", [new ScriptInstruction(OpCodes.Add, null!), new ScriptInstruction(OpCodes.Inc, [null!])]),
            new ScriptChunk("other", []) { Instructions = null! }
        ]);

        var errors = ScriptValidator.Validate(script).Errors;

        Assert.Equal(3, errors.Length);
        Assert.All(errors, e => Assert.Equal(ScriptValidationErrorCode.MissingData, e.Code));
    }
}
