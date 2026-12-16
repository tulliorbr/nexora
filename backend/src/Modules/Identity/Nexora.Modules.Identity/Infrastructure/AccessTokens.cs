using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Nexora.Modules.Identity.Infrastructure;

internal static class NexoraClaims
{
    public const string Subject = "sub";
    public const string SessionId = "sid";
}

/// <summary>
/// Signing keys from configuration (never from the repository). One <c>Active</c> key signs; all keys validate.
/// The ECDsa instances live for the whole process on purpose: Microsoft.IdentityModel caches signature providers
/// statically by key, so disposing them would break later signatures with the same key.
/// </summary>
internal sealed class SigningKeyRing
{
    public SigningKeyRing(IOptions<JwtOptions> options)
    {
        var keys = new List<ECDsaSecurityKey>();
        foreach (var key in options.Value.SigningKeys)
        {
            var ecdsa = ECDsa.Create();
            ecdsa.ImportFromPem(key.PrivateKeyPem.Replace("\\n", "\n", StringComparison.Ordinal));
            if (ecdsa.KeySize != 256)
            {
                throw new InvalidOperationException($"Signing key '{key.Kid}' must be an ES256 (P-256) key.");
            }

            var securityKey = new ECDsaSecurityKey(ecdsa) { KeyId = key.Kid };
            keys.Add(securityKey);
            if (string.Equals(key.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                ActiveKey ??= securityKey;
            }
        }

        ValidationKeys = keys;
        if (ActiveKey is null)
        {
            throw new InvalidOperationException("No Active signing key configured (Authentication:Jwt:SigningKeys).");
        }
    }

    public ECDsaSecurityKey ActiveKey { get; } = null!;

    public IReadOnlyList<SecurityKey> ValidationKeys { get; }
}

/// <summary>Issues the 10-minute access token: <c>sub</c>, <c>sid</c>, <c>jti</c>, <c>iat</c>, <c>exp</c> only (AUTH README §2.2).</summary>
internal sealed class AccessTokenIssuer(SigningKeyRing keys, IOptions<JwtOptions> options, TimeProvider clock)
{
    private readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    public TimeSpan Lifetime => TimeSpan.FromMinutes(options.Value.AccessTokenMinutes);

    public string Issue(Guid userId, Guid sessionId)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = options.Value.Issuer,
            Audience = options.Value.Audience,
            IssuedAt = now,
            NotBefore = now,
            Expires = now + Lifetime,
            Subject = new ClaimsIdentity(
            [
                new Claim(NexoraClaims.Subject, userId.ToString()),
                new Claim(NexoraClaims.SessionId, sessionId.ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            ]),
            SigningCredentials = new SigningCredentials(keys.ActiveKey, SecurityAlgorithms.EcdsaSha256),
        });
    }
}
