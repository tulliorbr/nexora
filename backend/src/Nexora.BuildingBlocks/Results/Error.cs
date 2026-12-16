namespace Nexora.BuildingBlocks.Results;

/// <summary>Category of a business error; drives the HTTP status mapping (specs/12-api-contracts).</summary>
public enum ErrorKind
{
    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    Gone,
    PreconditionRequired,
    TooManyRequests,
}

/// <summary>A business error with a stable machine-readable <see cref="Code"/> (e.g. <c>org.last_owner</c>).</summary>
public sealed record Error(string Code, string Message, ErrorKind Kind)
{
    public IReadOnlyDictionary<string, string[]>? FieldErrors { get; init; }

    public static Error NotFound(string message = "Recurso não encontrado.") =>
        new("resource.not_found", message, ErrorKind.NotFound);

    public static Error Validation(IReadOnlyDictionary<string, string[]> fieldErrors) =>
        new("validation.failed", "Um ou mais campos são inválidos.", ErrorKind.Validation) { FieldErrors = fieldErrors };
}
