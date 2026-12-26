using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using MessagePack;

namespace Cryptex.Test.LoadersTest;

public sealed class ScriptHeaderTest
{
    private static byte[] Sample() => ScriptLoader.Save(Args.Build("a", [], new ScriptInstruction(OpCodes.Print, [Args.Mem(0)])));

    private static string Refusal(byte[] data)
    {
        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, FileBytes.AllowDebug));
        var error = Assert.Single(result.Errors);
        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, error.Code);
        return error.Message;
    }

    [Fact]
    public void Header_HasTheDocumentedLayout() => Assert.Equal(FileBytes.Header, Sample()[..18]);

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void UnknownFormatVersion_IsRefusedFromTheHeaderAlone(byte version)
    {
        byte[] data = [.. "CRXB"u8, version, 0];

        Assert.Contains($"format version {version},", Refusal(data));
    }

    [Theory]
    [InlineData(5, 1, "format version 257")]
    [InlineData(12, 9, "build type 9")]
    [InlineData(13, 1, "reserved")]
    [InlineData(14, 1, "64 bytes, not 1.")]
    [InlineData(17, 0x80, "64 bytes, not -")]
    public void HeaderThatThisVmDoesNotSupport_IsRefused(int offset, byte value, string reason)
    {
        var data = Sample();
        data[offset] = value;

        Assert.Contains(reason, Refusal(data));
    }

    [Fact]
    public void VmVersion_ComesFromTheHeader()
    {
        var data = Sample();
        data[6] = 0;
        data[10] = 0;

        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, FileBytes.AllowDebug));
        Assert.Contains(result.Errors, e => e.Code == ScriptValidationErrorCode.InvalidVersion);
    }

    [Fact]
    public void FilesFromBeforeTheHeader_AreRefused()
    {
        const string SCRIPT =
            """{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":[{"Instructions":[],"ChunkName":"main"}]}""";

        Assert.Contains("CRXB", Refusal(MessagePackSerializer.ConvertFromJson(SCRIPT)));
        Assert.Contains("compiled again", Refusal(
            [.. "CRXB"u8, .. MessagePackSerializer.ConvertFromJson($$"""{"Script":{{SCRIPT}},"Constants":[]}""")]));
    }

    [Fact]
    public void ReadBuildType_OnlyReadsTheHeader()
    {
        byte[] release = [.. FileBytes.Header];
        release[12] = (byte)ScriptBuildType.Release;

        Assert.Equal(ScriptBuildType.Debug, ScriptLoader.ReadBuildType(FileBytes.Header));
        Assert.Equal(ScriptBuildType.Release, ScriptLoader.ReadBuildType(release));
        Assert.Null(ScriptLoader.ReadBuildType(FileBytes.Header.AsSpan(1)));
        Assert.Null(ScriptLoader.ReadBuildType([]));
    }
}
