using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test.LoadersTest;

public sealed class ScriptLoaderTest
{
    private static Script AddScript() => Args.Build("add_script",
        [VMValue.FromInteger(3), VMValue.FromInteger(7)],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Args.Mem(2), Args.Const(1)]),
        new ScriptInstruction(OpCodes.Add, [Args.Mem(1), Args.Mem(2)]));

    private static Script NopScript() => new Script("nop_script",
        [new ScriptChunk("main", [new ScriptInstruction(OpCodes.Nop)])], []);

    [Fact]
    public void Save_StartsWithTheMagicBytes()
    {
        var data = ScriptLoader.Save(NopScript());

        Assert.Equal(0x43, data[0]); // C
        Assert.Equal(0x52, data[1]); // R
        Assert.Equal(0x58, data[2]); // X
        Assert.Equal(0x42, data[3]); // B
    }

    [Fact]
    public void SaveLoad_Binary_RoundTrip_PreservesMetadataAndExecutes()
    {
        var original = AddScript();
        var data = ScriptLoader.Save(original);

        var loaded = ScriptLoader.Load(data, FileBytes.AllowDebug);

        Assert.NotNull(loaded);
        Assert.Equal(original.ScriptName, loaded.ScriptName);
        var executor = new Executor(loaded);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(10), executor.GetValueInMemory(1));
    }

    [Fact]
    public void Load_RefusesJson()
    {
        var json = """{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":[{"Instructions":[],"ChunkName":"main"}]}"""u8;

        Assert.Null(ScriptLoader.LoadAndValidate(json.ToArray(), out var result, FileBytes.AllowDebug));
        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, Assert.Single(result.Errors).Code);
    }

    [Fact]
    public void Load_ReturnsNull_ForEmptyData() => Assert.Null(ScriptLoader.Load([], FileBytes.AllowDebug));

    [Fact]
    public void Load_ReturnsNull_ForNonExistentPath() =>
        Assert.Null(ScriptLoader.Load(Path.Combine(Directory.GetCurrentDirectory(), "nonexistent.script"), FileBytes.AllowDebug));
}