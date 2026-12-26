using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test;

[Collection(ErrorOutput.NAME)]
public sealed class VMVersionTest
{
    private static VMVersion Parse(string version)
    {
        var parts = version.Split('.');
        return new VMVersion(int.Parse(parts[0]), ushort.Parse(parts[1]));
    }

    [Theory]
    [InlineData("1.0", "1.0", true)]
    [InlineData("1.0", "1.1", true)]
    [InlineData("1.0", "2.0", false)]
    [InlineData("1.1", "1.0", false)]
    [InlineData("1.1", "1.1", true)]
    [InlineData("1.1", "2.0", false)]
    [InlineData("2.0", "1.0", false)]
    [InlineData("2.0", "1.1", false)]
    [InlineData("2.0", "2.0", true)]
    public void ScriptRuns_OnTheSameMajorAndAnEqualOrNewerMinor(string script, string vm, bool runs)
        => Assert.Equal(runs, Parse(vm).CanRun(Parse(script)));

    public static TheoryData<int, ushort> IncompatibleVersions() => new()
    {
        { Executor.VM_VERSION.Major, (ushort)(Executor.VM_VERSION.Minor + 1) },
        { Executor.VM_VERSION.Major + 1, 0 },
        { int.MaxValue, ushort.MaxValue }
    };

    [Theory]
    [MemberData(nameof(IncompatibleVersions))]
    public void IncompatibleScript_IsRefusedEverywhere(int major, ushort minor)
    {
        var script = new Script("test", new VMVersion(major, minor), "main",
            [new ScriptChunk("main", [new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)])])],
            [VMValue.FromInteger(1)]);

        AssertIncompatible(ScriptValidator.Validate(script));
        Assert.Null(ScriptLoader.LoadAndValidate(ScriptLoader.Save(script), out var result, LoadersTest.FileBytes.AllowDebug));
        AssertIncompatible(result);

        var executor = new Executor(script);
        var text = ErrorOutput.Capture(() => Assert.False(executor.ExecuteScript()));
        Assert.Contains(ErrorCodes.VM2021_IncompatibleScriptVersion.ToMessage(), text);
        ErrorOutput.Capture(() => Assert.False(executor.ExecuteChunk()));
        Assert.Equal(VMValue.Undefined, executor.GetValueInMemory(0));
    }

    [Fact]
    public void IncompatibleFile_IsRefusedFromTheHeaderAlone()
    {
        var header = LoadersTest.FileBytes.Header.ToArray();
        header[6]++;

        Assert.Null(ScriptLoader.LoadAndValidate(header, out var result, LoadersTest.FileBytes.AllowDebug));
        AssertIncompatible(result);
    }

    private static void AssertIncompatible(ScriptValidationResult result)
        => Assert.Equal(ScriptValidationErrorCode.IncompatibleVersion, Assert.Single(result.Errors).Code);
}
