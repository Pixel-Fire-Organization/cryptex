using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test.LoadersTest;

public sealed class MissingDataTest
{
    private const string INC = """{"Code":5,"Args":[{"Value":0,"Type":2}]}""";

    private const string EMPTY_CHUNK = """{"Instructions":[{"Code":26,"Args":[]}]}""";

    private const string EMPTY_SCRIPT = """{"EntryPoint":0,"Chunks":[{"Instructions":[{"Code":26,"Args":[]}]}]}""";

    private static byte[] File(string script, string constants = "[]", string debug = "{}") =>
        FileBytes.FromJson($$"""{"Script":{{script}},"Constants":{{constants}},"Debug":{{debug}}}""");

    private static string ScriptJson(string chunks) => $$"""{"EntryPoint":0,"Chunks":{{chunks}}}""";

    private static string MainChunk(string instructions) => $$"""[{"Instructions":[{{instructions}},{"Code":26,"Args":[]}]}]""";

    [Fact]
    public void Load_CompleteFile_Succeeds() => Assert.NotNull(ScriptLoader.Load(File(ScriptJson(MainChunk(INC))), FileBytes.AllowDebug));

    [Theory]
    [InlineData("""{"Code":6,"Args":null}""")]
    [InlineData("""{"Code":5,"Args":[null]}""")]
    [InlineData("""{"Code":6,"Args":[{"Value":0,"Type":2},null]}""")]
    [InlineData("""{"Code":1,"Args":null}""")]
    public void Load_NullOperands_ReportsPosition(string instruction)
    {
        var data = File(ScriptJson(MainChunk($"{INC},{instruction}")),
            debug: """{"Chunks":[{"Index":0,"Name":"main"}]}""");

        Assert.Null(ScriptLoader.Load(data, FileBytes.AllowDebug));
        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, FileBytes.AllowDebug));
        var error = Assert.Single(result.Errors);
        Assert.Equal(ScriptValidationErrorCode.MissingData, error.Code);
        Assert.Equal("main", error.ChunkName);
        Assert.Equal(0, error.ChunkIndex);
        Assert.Equal(1, error.InstructionIndex);
    }

    [Fact]
    public void Load_NullChunk_ReportsMissingData()
    {
        var data = File(ScriptJson($"""[{EMPTY_CHUNK},null]"""), debug: """{"Chunks":[{"Index":1,"Name":"a"}]}""");

        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, FileBytes.AllowDebug));
        Assert.Equal(ScriptValidationErrorCode.MissingData, Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData("null", "[]")]
    [InlineData("""{"EntryPoint":0}""", "[]")]
    [InlineData("""{"EntryPoint":0,"Chunks":null}""", "[]")]
    [InlineData("""{"Chunks":[{"Instructions":[]}]}""", "[]")]
    [InlineData("""{"EntryPoint":0,"Chunks":[{"Instructions":null}]}""", "[]")]
    [InlineData(EMPTY_SCRIPT, "[null]")]
    [InlineData(EMPTY_SCRIPT, """[{"Kind":3,"Value":null}]""")]
    [InlineData(EMPTY_SCRIPT, """[{"Kind":1,"Value":null}]""")]
    [InlineData(EMPTY_SCRIPT, "[]", """{"Chunks":[{"Name":"a"}]}""")]
    [InlineData(EMPTY_SCRIPT, "[]", """{"Chunks":[{"Index":1,"Name":"a"}]}""")]
    [InlineData(EMPTY_SCRIPT, "[]", """{"Chunks":[{"Index":-1,"Name":"a"}]}""")]
    [InlineData(EMPTY_SCRIPT, "[]", """{"Chunks":[{"Index":0,"Name":"a"},{"Index":0,"Name":"b"}]}""")]
    [InlineData(EMPTY_SCRIPT, "[]", """{"Chunks":[{"Index":0,"Variables":[{"Number":0}]}]}""")]
    public void Load_UnreadableFile_ReportsCouldNotLoad(string script, string constants, string debug = "{}")
    {
        Assert.Null(ScriptLoader.LoadAndValidate(File(script, constants, debug), out var result, FileBytes.AllowDebug));
        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, Assert.Single(result.Errors).Code);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    public void Load_EntryPointOutsideTheScript_IsReported(int entryPoint)
    {
        var data = File($$"""{"EntryPoint":{{entryPoint}},"Chunks":[{{EMPTY_CHUNK}}]}""");

        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, FileBytes.AllowDebug));
        Assert.Equal(ScriptValidationErrorCode.InvalidEntryPoint, Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Load_DebugDataBeforeTheScript_IsApplied()
    {
        var data = FileBytes.FromJson(
            $$"""{"Debug":{"ScriptName":"a","Chunks":[{"Index":0,"Name":"start"}]},"Script":{{EMPTY_SCRIPT}}}""");

        var script = ScriptLoader.Load(data, FileBytes.AllowDebug);

        Assert.Equal("a", script!.ScriptName);
        Assert.Equal("start", script.Chunks[0].ChunkName);
    }

    [Fact]
    public void Validate_ReportsEveryMissingPart()
    {
        var script = new Script("a",
        [
            Args.Chunk("main", [new ScriptInstruction(OpCodes.Add, null!), new ScriptInstruction(OpCodes.Inc, [null!])]),
            new ScriptChunk("other", []) { Instructions = null! }
        ]);

        var errors = ScriptValidator.Validate(script).Errors;

        Assert.Equal(3, errors.Length);
        Assert.All(errors, e => Assert.Equal(ScriptValidationErrorCode.MissingData, e.Code));
    }
}
