using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Nexora.Modules.Identity.Domain;

namespace Nexora.Modules.Identity.Infrastructure;

internal enum PasswordCheck
{
    Failed,
    Success,
    SuccessRehashNeeded,
}

/// <summary>ASP.NET Core Identity's PBKDF2 hasher (ADR-002) without UserManager. A dummy hash keeps the timing of
/// "unknown e-mail" equal to "wrong password" (AUTH-003.FR-03).</summary>
internal sealed class PasswordHashing
{
    private readonly PasswordHasher<User> _hasher;
    private readonly string _dummyHash;

    public PasswordHashing(IOptions<PasswordHashingOptions> options)
    {
        _hasher = new PasswordHasher<User>(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
            IterationCount = options.Value.Iterations,
        }));
        _dummyHash = _hasher.HashPassword(null!, Guid.NewGuid().ToString("N"));
    }

    public string Hash(string password) => _hasher.HashPassword(null!, password);

    public PasswordCheck Verify(string hash, string password) => _hasher.VerifyHashedPassword(null!, hash, password) switch
    {
        PasswordVerificationResult.Success => PasswordCheck.Success,
        PasswordVerificationResult.SuccessRehashNeeded => PasswordCheck.SuccessRehashNeeded,
        _ => PasswordCheck.Failed,
    };

    /// <summary>Burns the same CPU time as a real verification; always fails.</summary>
    public void VerifyDummy(string password) => _hasher.VerifyHashedPassword(null!, _dummyHash, password);
}
