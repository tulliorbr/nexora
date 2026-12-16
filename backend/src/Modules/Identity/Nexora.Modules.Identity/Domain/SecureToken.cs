using System.Buffers.Text;
using System.Security.Cryptography;

namespace Nexora.Modules.Identity.Domain;

/// <summary>Opaque one-time tokens: 256 random bits, base64url for transport, SHA-256 at rest (NFR-SEC-06).</summary>
internal static class SecureToken
{
    public const int ByteLength = 32;

    public static (string Token, byte[] Hash) Generate()
    {
        var bytes = RandomNumberGenerator.GetBytes(ByteLength);
        return (Base64Url.EncodeToString(bytes), SHA256.HashData(bytes));
    }

    /// <summary>Hashes a presented token; returns <c>null</c> when it is not a well-formed 256-bit token.</summary>
    public static byte[]? HashOf(string? token)
    {
        // Base64Url.TryDecodeFromChars throws on malformed input, so validate first.
        if (string.IsNullOrEmpty(token) || token.Length > 64 || !Base64Url.IsValid(token, out var length) || length != ByteLength)
        {
            return null;
        }

        Span<byte> buffer = stackalloc byte[48];
        if (!Base64Url.TryDecodeFromChars(token, buffer, out var written) || written != ByteLength)
        {
            return null;
        }

        return SHA256.HashData(buffer[..written]);
    }
}
