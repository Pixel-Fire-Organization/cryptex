using System.Security.Cryptography;
using Cryptex.VM.Execution.Scripts.Validation;

namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>
///     ECDSA with the curve P-256 and SHA-256. The signature covers the whole file except itself, so also the build
///     type in the header.
/// </summary>
internal static class ScriptSignature
{
    /// <summary>Two numbers of 32 bytes. The other format, DER, has no fixed size.</summary>
    internal const DSASignatureFormat FORMAT = DSASignatureFormat.IeeeP1363FixedFieldConcatenation;

    internal const int SIZE = 64;

    private const int CONTENT_START = ScriptHeader.SIZE + SIZE;

    // An exported P-256 key always starts with these bytes, which name the curve. The curve's name in .NET depends on
    // the platform, and the key size does not tell P-256 from other curves with 256 bits.
    private static ReadOnlySpan<byte> P256Prefix =>
    [
        0x30, 0x59, 0x30, 0x13, 0x06, 0x07, 0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x02, 0x01,
        0x06, 0x08, 0x2A, 0x86, 0x48, 0xCE, 0x3D, 0x03, 0x01, 0x07, 0x03, 0x42, 0x00
    ];

    /// <exception cref="ArgumentException">The key is not on the curve P-256.</exception>
    internal static void CheckCurve(ECDsa key)
    {
        if (!key.ExportSubjectPublicKeyInfo().AsSpan().StartsWith(P256Prefix))
            throw new ArgumentException("Script files are signed with keys on the curve P-256 only.", nameof(key));
    }

    /// <summary>Fills in the signature of a file that is otherwise complete.</summary>
    internal static void Sign(Span<byte> file, ECDsa privateKey)
        => privateKey.SignHash(Hash(file), FORMAT).CopyTo(file[ScriptHeader.SIZE..CONTENT_START]);

    /// <returns>Why the file is not accepted, or <c>null</c> when it is.</returns>
    internal static ScriptValidationError? Check(ReadOnlySpan<byte> file, ScriptHeader header, ScriptLoadOptions options)
    {
        var isDebug = header.BuildType is ScriptBuildType.Debug;
        if (isDebug && !options.AllowDebugScripts)
            return new ScriptValidationError(ScriptValidationErrorCode.DebugNotAllowed,
                $"This is a debug script. Only signed release scripts are accepted unless {nameof(ScriptLoadOptions)}.{nameof(ScriptLoadOptions.AllowDebugScripts)} is set.");

        if (header.SignatureLength == 0)
            return isDebug ? null : Invalid("The release script is not signed.");

        var hash = Hash(file);
        foreach (var key in options.PublicKeys)
            if (key.Verify(hash, file[ScriptHeader.SIZE..CONTENT_START]))
                return null;

        return Invalid(options.PublicKeys.Count == 0
            ? "The script is signed, but the loader was given no public key to verify it."
            : "The signature fits none of the public keys. The script was changed, or someone else signed it.");
    }

    private static byte[] Hash(ReadOnlySpan<byte> file)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(file[..ScriptHeader.SIZE]);
        hash.AppendData(file[CONTENT_START..]);
        return hash.GetHashAndReset();
    }

    private static ScriptValidationError Invalid(string message) =>
        new(ScriptValidationErrorCode.InvalidSignature, message);
}
