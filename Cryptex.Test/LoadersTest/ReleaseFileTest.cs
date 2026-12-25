using System.Security.Cryptography;
using System.Text;
using Cryptex.VM.Composition;
using Cryptex.VM.Execution.OperationCodes;
using Cryptex.VM.Execution.Scripts.Loaders;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.Test.LoadersTest;

[Collection(ErrorOutput.NAME)]
public sealed class ReleaseFileTest : IDisposable
{
    private readonly ECDsa m_key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly ECDsa m_otherKey = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly Action<Exception> m_writeException = PrintingDelegates.WriteException;

    public ReleaseFileTest() => PrintingDelegates.WriteException = _ => { };

    public void Dispose()
    {
        PrintingDelegates.WriteException = m_writeException;
        m_key.Dispose();
        m_otherKey.Dispose();
    }

    private static ScriptLoadOptions Accept(params ECDsa[] keys)
        => new() { PublicKeys = [.. keys.Select(ScriptPublicKey.FromKey)] };

    // Two chunks, and it does not start at the first one.
    private static Script Sample(int result = 7)
    {
        var composer = ScriptComposer.Create("secret script");
        composer.AddConstant(VMValue.FromInteger(result));
        return composer
            .WithEntryPoint("secret start")
            .AddChunk("secret helper", c => c.Emit(OpCodes.Load, Args.Mem(0), Args.Const(0)))
            .AddChunk("secret start", c => c
                .MarkSource(3, 5)
                .NameLabel("secret label")
                .NameVariable(1, "secret variable")
                .Emit(OpCodes.Load, Args.Mem(1), Args.Const(0)))
            .Build();
    }

    private static ScriptValidationErrorCode Refusal(byte[] data, ScriptLoadOptions? options)
    {
        Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, options));
        return Assert.Single(result.Errors).Code;
    }

    [Fact]
    public void ReleaseScript_RunsByIndexWithoutNames()
    {
        var script = ScriptLoader.LoadAndValidate(ScriptLoader.SaveRelease(Sample(), m_key), out var result, Accept(m_key));

        Assert.True(result.IsValid);
        Assert.Equal(ScriptBuildType.Release, script!.BuildType);
        Assert.Null(script.ScriptName);
        Assert.All(script.Chunks, chunk => Assert.Null(chunk.ChunkName));
        Assert.All(script.Chunks, chunk => Assert.Null(chunk.DebugData));

        var executor = new Executor(script);
        Assert.True(executor.ExecuteScript());
        Assert.Equal(VMValue.FromInteger(7), executor.GetValueInMemory(1));
        Assert.Equal(VMValue.Undefined, executor.GetValueInMemory(0));

        Assert.False(executor.ExecuteChunk("secret helper"));
        Assert.False(executor.ExecuteChunk(2));
        Assert.False(executor.ExecuteChunk(-1));
        Assert.True(executor.ExecuteChunk(0));
        Assert.Equal(VMValue.FromInteger(7), executor.GetValueInMemory(0));
    }

    [Fact]
    public void OnlyDebugFiles_ContainNames()
    {
        Assert.Equal(5, Count(ScriptLoader.Save(Sample())));
        Assert.Equal(0, Count(ScriptLoader.SaveRelease(Sample(), m_key)));

        static int Count(byte[] file) => Encoding.UTF8.GetString(file).Split("secret").Length - 1;
    }

    [Fact]
    public void DebugFile_KeepsEverything()
    {
        var script = ScriptLoader.Load(ScriptLoader.Save(Sample()), FileBytes.AllowDebug)!;

        Assert.Equal(ScriptBuildType.Debug, script.BuildType);
        Assert.Equal("secret script", script.ScriptName);
        Assert.Equal(["secret helper", "secret start"], script.Chunks.Select(chunk => chunk.ChunkName));
        Assert.Equal(1, script.EntryPoint);
        Assert.Null(script.Chunks[0].DebugData);
        var data = script.Chunks[1].DebugData!;
        Assert.Equal([new SourcePosition(0, 3, 5)], data.Positions);
        Assert.Equal([new DebugName(0, "secret label")], data.Labels);
        Assert.Equal([new DebugName(1, "secret variable")], data.Variables);
    }

    [Fact]
    public void EveryChangedByte_IsRefused()
    {
        var data = ScriptLoader.SaveRelease(Sample(), m_key);
        var options = Accept(m_key) with { AllowDebugScripts = true };
        Assert.NotNull(ScriptLoader.Load(data, options));

        for (var i = 0; i < data.Length; i++)
            foreach (var change in (byte[])[1, 0x80, 0xFF])
            {
                data[i] ^= change;
                Assert.Null(ScriptLoader.LoadAndValidate(data, out var result, options));
                // Behind the header only the signature may decide. Otherwise unverified content would be read.
                if (i >= 18)
                    Assert.Equal(ScriptValidationErrorCode.InvalidSignature, Assert.Single(result.Errors).Code);
                data[i] ^= change;
            }

        for (var length = 0; length < data.Length; length++)
            Assert.Null(ScriptLoader.Load(data[..length], options));
        Assert.Null(ScriptLoader.Load([.. data, 0], options));
    }

    [Fact]
    public void ReleaseFileMarkedAsDebug_IsRefusedByDefault()
    {
        var data = ScriptLoader.SaveRelease(Sample(), m_key);
        data[12] = 0;
        data[14] = 0;
        byte[] unsigned = [.. data[..18], .. data[(18 + 64)..]];

        Assert.Equal(ScriptValidationErrorCode.DebugNotAllowed, Refusal(unsigned, Accept(m_key)));
        Assert.Equal(ScriptValidationErrorCode.DebugNotAllowed, Refusal(unsigned, null));
        Assert.NotNull(ScriptLoader.Load(unsigned, FileBytes.AllowDebug));
    }

    [Fact]
    public void MissingOrForeignSignature_IsRefused()
    {
        var data = ScriptLoader.SaveRelease(Sample(), m_key);
        byte[] unsigned = [.. data[..14], 0, 0, 0, 0, .. data[(18 + 64)..]];
        var other = ScriptLoader.SaveRelease(Sample(8), m_key);
        byte[] signatureOfAnotherFile = [.. data[..18], .. other[18..(18 + 64)], .. data[(18 + 64)..]];

        Assert.Equal(ScriptValidationErrorCode.InvalidSignature, Refusal(unsigned, Accept(m_key)));
        Assert.Equal(ScriptValidationErrorCode.InvalidSignature, Refusal(signatureOfAnotherFile, Accept(m_key)));
        Assert.Equal(ScriptValidationErrorCode.InvalidSignature, Refusal(data, Accept(m_otherKey)));
        Assert.Equal(ScriptValidationErrorCode.InvalidSignature, Refusal(data, null));
        Assert.Equal(ScriptValidationErrorCode.InvalidSignature, Refusal(data, FileBytes.AllowDebug));
    }

    [Fact]
    public void AnyOfSeveralKeys_IsEnough()
        => Assert.NotNull(ScriptLoader.Load(ScriptLoader.SaveRelease(Sample(), m_key), Accept(m_otherKey, m_key)));

    [Fact]
    public void SignedDebugFile_IsVerifiedToo()
    {
        var data = ScriptLoader.Save(Sample(), m_key);

        Assert.Equal(ScriptValidationErrorCode.DebugNotAllowed, Refusal(data, Accept(m_key)));
        Assert.NotNull(ScriptLoader.Load(data, Accept(m_key) with { AllowDebugScripts = true }));
        Assert.Equal(ScriptValidationErrorCode.InvalidSignature,
            Refusal(data, Accept(m_otherKey) with { AllowDebugScripts = true }));
    }

    [Fact]
    public void PublicKey_CanBeImported()
    {
        var bytes = m_key.ExportSubjectPublicKeyInfo();
        var options = new ScriptLoadOptions { PublicKeys = [ScriptPublicKey.Import(bytes)] };

        Assert.NotNull(ScriptLoader.Load(ScriptLoader.SaveRelease(Sample(), m_key), options));
        Assert.Throws<ArgumentException>(() => ScriptPublicKey.Import([]));
        Assert.Throws<ArgumentException>(() => ScriptPublicKey.Import([1, 2, 3]));
        Assert.Throws<ArgumentException>(() => ScriptPublicKey.Import([.. bytes, 0]));
    }

    [Theory]
    [InlineData("1.3.132.0.34")] // P-384
    [InlineData("1.3.36.3.3.2.8.1.1.7")] // brainpoolP256r1, which also has 256 bits
    public void OtherCurves_AreRefusedAsKeys(string curve)
    {
        ECDsa key;
        try
        {
            key = ECDsa.Create(ECCurve.CreateFromValue(curve));
        }
        catch (Exception ex) when (ex is CryptographicException or PlatformNotSupportedException)
        {
            return; // Not every platform has every curve.
        }

        using (key)
        {
            Assert.Throws<ArgumentException>(() => ScriptPublicKey.FromKey(key));
            Assert.Throws<ArgumentException>(() => ScriptPublicKey.Import(key.ExportSubjectPublicKeyInfo()));
            Assert.Throws<ArgumentException>(() => ScriptLoader.SaveRelease(Sample(), key));
        }
    }

    [Fact]
    public void ReleaseWithoutKey_CannotBeMade()
        => Assert.Throws<ArgumentException>(() => BinaryScriptSerializer.Serialize(Sample(), ScriptBuildType.Release));

    [Fact]
    public void ErrorsInReleaseScripts_NameTheChunkByIndex()
    {
        var script = Sample();
        script.Chunks[1].Instructions[0] = new ScriptInstruction(OpCodes.Term);

        Assert.Null(ScriptLoader.LoadAndValidate(ScriptLoader.SaveRelease(script, m_key), out var result, Accept(m_key)));

        var error = Assert.Single(result.Errors);
        Assert.Equal((1, "", 0), (error.ChunkIndex, error.ChunkName, error.InstructionIndex));
        Assert.Contains("in chunk 1 ", error.Message);
    }

    [Fact]
    public void Composer_KeepsTheEntryPointOfAScriptWithoutNames()
    {
        var release = ScriptLoader.Load(ScriptLoader.SaveRelease(Sample(), m_key), Accept(m_key))!;

        var copy = ScriptComposer.FromExisting(release).Build();

        Assert.Equal(1, copy.EntryPoint);
        Assert.True(ScriptValidator.Validate(copy).IsValid);
    }

    [Fact]
    public void Composer_FindsTheEntryPointAfterRemovingAChunk()
    {
        var copy = ScriptComposer.FromExisting(Sample()).RemoveChunk("secret helper").Build();

        Assert.Equal(0, copy.EntryPoint);
    }
}
