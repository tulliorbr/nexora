using Nexora.BuildingBlocks.Results;
using Nexora.Modules.Identity.Domain;

namespace Nexora.Modules.Identity.Application;

/// <summary>Error codes of AUTH README §4. Messages are generic on purpose (no account enumeration).</summary>
internal static class IdentityErrors
{
    public static readonly Error InvalidCredentials =
        new("auth.invalid_credentials", "E-mail ou senha inválidos.", ErrorKind.Unauthorized);

    public static readonly Error EmailNotVerified =
        new("auth.email_not_verified", "Confirme seu e-mail para entrar. Podemos reenviar o link.", ErrorKind.Forbidden);

    public static readonly Error TokenInvalid =
        new("auth.token_invalid", "Este link é inválido ou expirou. Solicite um novo.", ErrorKind.Validation);

    public static readonly Error CurrentPasswordInvalid =
        new("auth.current_password_invalid", "A senha atual está incorreta.", ErrorKind.Validation)
        {
            FieldErrors = new Dictionary<string, string[]> { ["currentPassword"] = ["A senha atual está incorreta."] },
        };

    public static readonly Error PasswordNotSet =
        new("auth.password_not_set", "Sua conta não tem senha. Use \"Esqueci a senha\" para definir uma.", ErrorKind.Conflict);

    public static readonly Error Unauthenticated =
        new("auth.unauthenticated", "Autenticação necessária.", ErrorKind.Unauthorized);

    public static Error PasswordPolicy(IEnumerable<PasswordViolation> violations, string field = "password") =>
        new("auth.password_policy", "A senha não atende à política.", ErrorKind.Validation)
        {
            FieldErrors = new Dictionary<string, string[]> { [field] = [.. violations.Select(Domain.PasswordPolicy.Message)] },
        };
}

/// <summary>Uniform <c>202</c> body for flows that must not reveal whether an account exists (NFR-SEC-07).</summary>
internal sealed record AcceptedResponse(string Status, string Message)
{
    public static AcceptedResponse Of(string message) => new("accepted", message);
}
