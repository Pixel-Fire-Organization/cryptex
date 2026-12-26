using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;

namespace Cryptex.Test.LoadersTest;

public sealed class BinaryScriptSerializerTest
{
    private static Script AddScript() => Args.Build("add_script",
        [VMValue.FromInteger(5), VMValue.FromInteger(6)],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Args.Mem(2), Args.Const(1)]),
        new ScriptInstruction(OpCodes.Add,  [Args.Mem(1), Args.Mem(2)]));

    private static Script FloatScript() => Args.Build("float_script",
        [VMValue.FromFloat(5.5m), VMValue.FromFloat(2.5m)],
        new ScriptInstruction(OpCodes.Load,  [Args.Mem(1), Args.Const(0)]),
        new ScriptInstruction(OpCodes.Load,  [Args.Mem(2), Args.Const(1)]),
        new ScriptInstruction(OpCodes.AddF,  [Args.Mem(1), Args.Mem(2)]));

    // A chunk with no instructions: the execution loop completes immediately and succeeds.
    private static Script EmptyScript() => new Script("empty_script",
        [new ScriptChunk("main", [])], []);

    private static Script NopScript() => new Script("nop_script",
        [new ScriptChunk("main", [new ScriptInstruction(OpCodes.Nop)])], []);

    [Fact]
    public void Serialize_ProducesMagicHeader()
    {
        var data = BinaryScriptSerializer.Serialize(NopScript());

        Assert.Equal(0x43, data[0]); // C
        Assert.Equal(0x52, data[1]); // R
        Assert.Equal(0x58, data[2]); // X
        Assert.Equal(0x42, data[3]); // B
    }

    [Fact]
    public void RoundTrip_PreservesMetadata()
    {
        var original = new Script("my_script", Executor.VM_VERSION, "entry",
            [new ScriptChunk("other", []), new ScriptChunk("entry", [new ScriptInstruction(OpCodes.Nop)])], []);

        var loaded = BinaryScriptSerializer.Deserialize(BinaryScriptSerializer.Serialize(original), out _, FileBytes.AllowDebug);

        Assert.NotNull(loaded);
        Assert.Equal("my_script",           loaded.ScriptName);
        Assert.Equal(1,                     loaded.EntryPoint);
        Assert.Equal(Executor.VM_VERSION,   loaded.VMVersion);
    }

    [Fact]
    public void RoundTrip_PreservesMultipleChunks()
    {
        var original = new Script("multi", [
            new ScriptChunk("main",   [new ScriptInstruction(OpCodes.Nop)]),
            new ScriptChunk("helper", [new ScriptInstruction(OpCodes.Nop), new ScriptInstruction(OpCodes.Nop)])
        ], []);

        var loaded = BinaryScriptSerializer.Deserialize(BinaryScriptSerializer.Serialize(original), out _, FileBytes.AllowDebug);

        Assert.NotNull(loaded);
        Assert.Equal(2,        loaded.Chunks.Length);
        Assert.Equal("main",   loaded.Chunks[0].ChunkName);
        Assert.Equal("helper", loaded.Chunks[1].ChunkName);
        Assert.Single(         loaded.Chunks[0].Instructions);
        Assert.Equal(2,        loaded.Chunks[1].Instructions.Length);
    }

    [Fact]
    public void RoundTrip_PreservesInstructionCodes()
    {
        var loaded = BinaryScriptSerializer.Deserialize(BinaryScriptSerializer.Serialize(AddScript()), out _, FileBytes.AllowDebug);

        Assert.NotNull(loaded);
        Assert.Equal(OpCodes.Load, loaded.Chunks[0].Instructions[0].Code);
        Assert.Equal(OpCodes.Load, loaded.Chunks[0].Instructions[1].Code);
        Assert.Equal(OpCodes.Add,  loaded.Chunks[0].Instructions[2].Code);
    }

    [Fact]
    public void RoundTrip_WithIntegerConstants_ExecutesCorrectly()
    {
        var loaded = BinaryScriptSerializer.Deserialize(BinaryScriptSerializer.Serialize(AddScript()), out _, FileBytes.AllowDebug);

        Assert.NotNull(loaded);
        var executor = TestExecutor.Create(loaded);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(11), executor.GetValueInMemory(1));
        Assert.Equal(VMValue.FromInteger(6),  executor.GetValueInMemory(2));
    }

    [Fact]
    public void RoundTrip_WithFloatConstants_ExecutesCorrectly()
    {
        var loaded = BinaryScriptSerializer.Deserialize(BinaryScriptSerializer.Serialize(FloatScript()), out _, FileBytes.AllowDebug);

        Assert.NotNull(loaded);
        var executor = TestExecutor.Create(loaded);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromFloat(8.0m), executor.GetValueInMemory(1));
    }

    [Fact]
    public void Deserialize_ReturnsNull_ForCorruptPayload()
    {
        // Valid header, but the payload after it is garbage.
        byte[] corrupt = [.. FileBytes.Header, 0xFF, 0xFE, 0xFD];

        Assert.Null(BinaryScriptSerializer.Deserialize(corrupt, out _, FileBytes.AllowDebug));
    }

    // If this has to change, files that people have saved can no longer be read. Raise the format version then.
    private const string SAVED_FILE =
        "43525842010001000000000000000000000083A653637269707482AA456E747279506F696E7400A64368756E6B739281AC49" +
        "6E737472756374696F6E739382A4436F64652AA4417267739282A556616C7565CCC8A4547970650282A556616C756500A454" +
        "7970650182A4436F64653FA4417267739282A556616C7565FFA4547970650282A556616C7565CE00011170A4547970650382" +
        "A4436F646501A4417267739081AC496E737472756374696F6E7390A9436F6E7374616E74739482A44B696E6401A556616C75" +
        "65A42D33303082A44B696E6402A556616C7565A4312E353082A44B696E6403A556616C7565A574C3AB787482A44B696E6400" +
        "A556616C7565A0A5446562756782AA5363726970744E616D65A464656D6FA64368756E6B739285A5496E64657800A44E616D" +
        "65A46D61696EA9506F736974696F6E7390A64C6162656C7390A95661726961626C65739085A5496E64657801A44E616D65A5" +
        "C3BC6EC3AFA9506F736974696F6E739183AB496E737472756374696F6E00A44C696E6501A6436F6C756D6ECD012CA64C6162" +
        "656C739182A64E756D62657200A44E616D65A56CC3B66F70A95661726961626C65739182A64E756D62657202A44E616D65A1" +
        "78";

    [Fact]
    public void SavedBytes_DoNotChange()
    {
        var script = new Script("demo",
        [
            new ScriptChunk("main",
            [
                new ScriptInstruction(OpCodes.Load, [Args.Mem(200), Args.Const(0)]),
                new ScriptInstruction(OpCodes.ShrMem, [Args.Mem(-1), Args.Label(70_000)]),
                new ScriptInstruction(OpCodes.Nop)
            ]),
            new ScriptChunk("ünï", [])
            {
                DebugData = new ChunkDebugData
                {
                    Positions = [new SourcePosition(0, 1, 300)], Labels = [new DebugName(0, "löop")], Variables = [new DebugName(2, "x")]
                }
            }
        ], [VMValue.FromInteger(-300), VMValue.FromFloat(1.50m), VMValue.FromString("tëxt"), VMValue.Undefined]);

        Assert.Equal(SAVED_FILE, Convert.ToHexString(BinaryScriptSerializer.Serialize(script)));

        var loaded = BinaryScriptSerializer.Deserialize(Convert.FromHexString(SAVED_FILE), out _, FileBytes.AllowDebug);
        Assert.NotNull(loaded);
        Assert.Equal(SAVED_FILE, Convert.ToHexString(BinaryScriptSerializer.Serialize(loaded)));
    }
}
