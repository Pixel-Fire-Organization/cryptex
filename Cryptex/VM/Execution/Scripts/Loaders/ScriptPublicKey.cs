using System.Security.Cryptography;

namespace Cryptex.VM.Execution.Scripts.Loaders;

/// <summary>The public half of a publisher's ECDSA P-256 key. It verifies script files and is not a secret.</summary>
public sealed class ScriptPublicKey
{
    private readonly byte[] m_subjectPublicKeyInfo;

    private ScriptPublicKey(byte[] subjectPublicKeyInfo) => m_subjectPublicKeyInfo = subjectPublicKeyInfo;

    /// <param name="subjectPublicKeyInfo">The key as <see cref="AsymmetricAlgorithm.ExportSubjectPublicKeyInfo" /> writes it.</param>
    /// <exception cref="ArgumentException">The data is not a public key on the curve P-256.</exception>
    public static ScriptPublicKey Import(ReadOnlySpan<byte> subjectPublicKeyInfo)
    {
        using var key = ECDsa.Create();
        try
        {
            key.ImportSubjectPublicKeyInfo(subjectPublicKeyInfo, out var read);
            if (read != subjectPublicKeyInfo.Length)
                throw new ArgumentException("Unexpected bytes follow the public key.", nameof(subjectPublicKeyInfo));
        }
        catch (CryptographicException ex)
        {
            throw new ArgumentException("The data is not an ECDSA public key.", nameof(subjectPublicKeyInfo), ex);
        }

        return FromKey(key);
    }

    /// <param name="key">A key pair or a public key. Only the public half is kept.</param>
    /// <exception cref="ArgumentException">The key is not on the curve P-256.</exception>
    public static ScriptPublicKey FromKey(ECDsa key)
    {
        ScriptSignature.CheckCurve(key);
        return new ScriptPublicKey(key.ExportSubjectPublicKeyInfo());
    }

    // An ECDsa object must not be used by several threads at once, but options are shared.
    internal bool Verify(ReadOnlySpan<byte> hash, ReadOnlySpan<byte> signature)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(m_subjectPublicKeyInfo, out _);
        return key.VerifyHash(hash, signature, ScriptSignature.FORMAT);
    }
}
