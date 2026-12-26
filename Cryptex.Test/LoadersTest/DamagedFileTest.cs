using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;
using MessagePack;

namespace Cryptex.Test.LoadersTest;

/// <summary>Whatever the bytes are, the loader returns a valid script, or <c>null</c> and the reason.</summary>
[Collection(ErrorOutput.NAME)]
public sealed class DamagedFileTest : IDisposable
{
    private const string EMPTY_SCRIPT =
        """{"VMVersion":1,"ScriptName":"a","EntryPointName":"main","Chunks":[{"Instructions":[],"ChunkName":"main"}]}""";

    private readonly Action<Exception> m_writeException = PrintingDelegates.WriteException;

    public DamagedFileTest() => PrintingDelegates.WriteException = _ => { };

    public void Dispose() => PrintingDelegates.WriteException = m_writeException;

    private static byte[] Sample() => ScriptLoader.Save(Args.Build("sample",
        [VMValue.FromInteger(300), VMValue.FromFloat(1.50m), VMValue.FromString("text")],
        new ScriptInstruction(OpCodes.Load, [Args.Mem(0), Args.Const(0)]),
        new ScriptInstruction(OpCodes.Load, [Args.Mem(1), Args.Const(2)]),
        new ScriptInstruction(OpCodes.Print, [Args.Mem(1)])));

    private static ScriptValidationError AssertRefused(byte[] data, ExecutorLimits? limits = null)
    {
        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, limits));
        return Assert.Single(result.Errors);
    }

    private static void AssertNeverThrows(byte[] data)
    {
        var script = ScriptLoader.LoadAndValidate(data, out var result);

        Assert.Equal(script is not null, result.IsValid);
        Assert.All(result.Errors, e => Assert.NotEmpty(e.Message));
    }

    [Fact]
    public void UnknownConstantKind_IsRefusedWithReason()
    {
        byte[] data = [.. "CRXB"u8, .. MessagePackSerializer.ConvertFromJson(
            $$"""{"Script":{{EMPTY_SCRIPT}},"Constants":[{"Kind":1,"Value":"1"},{"Kind":9,"Value":"1"}]}""")];

        var error = AssertRefused(data);

        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, error.Code);
        Assert.Contains("Constant 1 has the unknown kind 9", error.Message);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(100)]
    public void ExtraBytes_AreRefusedWithReason(int count)
    {
        var error = AssertRefused([.. Sample(), .. new byte[count]]);

        Assert.Equal(ScriptValidationErrorCode.CouldNotLoad, error.Code);
        Assert.Contains($"{count} unexpected byte(s)", error.Message);
    }

    [Fact]
    public void ExtraBytesInTheOldForm_AreRefused()
        => AssertRefused([.. MessagePackSerializer.ConvertFromJson(EMPTY_SCRIPT), 0]);

    [Fact]
    public void UndefinedConstant_StillLoads()
        => Assert.NotNull(ScriptLoader.Load(ScriptLoader.Save(Args.Build("a", [VMValue.Undefined]))));

    [Fact]
    public void FileAboveTheSizeLimit_IsRefused()
    {
        var data = Sample();
        var limits = new ExecutorLimits { MaxFileSize = data.Length - 1 };
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(path, data);

            Assert.Equal(ScriptValidationErrorCode.FileTooLarge, AssertRefused(data, limits).Code);
            Assert.Null(ScriptLoader.LoadAndValidate(path, out var result, limits));
            Assert.Equal(ScriptValidationErrorCode.FileTooLarge, Assert.Single(result.Errors).Code);

            var enough = new ExecutorLimits { MaxFileSize = data.Length };
            Assert.NotNull(ScriptLoader.Load(data, enough));
            Assert.NotNull(ScriptLoader.Load(path, enough));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void EveryTruncatedFile_IsRefused()
    {
        var data = Sample();
        for (var length = 0; length < data.Length; length++)
        {
            Assert.Null(ScriptLoader.LoadAndValidate(data[..length], out var result));
            Assert.NotEmpty(result.Errors);
        }
    }

    [Fact]
    public void EverySingleChangedByte_NeverThrows()
    {
        var data = Sample();
        for (var i = 0; i < data.Length; i++)
        {
            var original = data[i];
            for (var value = 0; value <= byte.MaxValue; value++)
            {
                data[i] = (byte)value;
                AssertNeverThrows(data);
            }

            data[i] = original;
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("CRXB")]
    [InlineData("{")]
    public void RandomBytes_NeverThrow(string prefix)
    {
        var random = new Random(28);
        byte[] start = [.. prefix.Select(c => (byte)c)];
        for (var i = 0; i < 5_000; i++)
        {
            var bytes = new byte[random.Next(200)];
            random.NextBytes(bytes);
            AssertNeverThrows([.. start, .. bytes]);
        }
    }

    [Fact]
    public void DeeplyNestedJson_IsRefused()
        => AssertRefused([.. "{\"x\":"u8, .. Enumerable.Repeat((byte)'[', 1_000_000)]);

    [Fact]
    public void DeeplyNestedData_IsRefused()
    {
        var nested = new byte[1_000_000];
        Array.Fill(nested, (byte)0x91); // An array with one element, which is again an array.

        AssertRefused([.. "CRXB"u8, .. nested]);
        AssertRefused([.. nested]);
        // Under a key that the envelope does not know, which is skipped.
        AssertRefused([.. "CRXB"u8, 0x81, 0xA1, (byte)'x', .. nested]);
    }
}
