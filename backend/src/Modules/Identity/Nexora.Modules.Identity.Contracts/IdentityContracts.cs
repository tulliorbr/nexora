namespace Nexora.Modules.Identity.Contracts;

/// <summary>The authenticated user of the current request (from the validated access token).</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>User id (<c>sub</c>). Throws when not authenticated.</summary>
    Guid UserId { get; }

    /// <summary>Session id (<c>sid</c>). Throws when not authenticated.</summary>
    Guid SessionId { get; }
}

/// <summary>Active organization of a user, as returned by login (AUTH-003.FR-07).</summary>
public sealed record UserOrganization(Guid Id, string Slug, string Name, string Role);

/// <summary>
/// Lists the organizations where the user has an active membership. Implemented by the Organizations module
/// (dependency inversion: Identity never references Organizations). Until M3 the default returns an empty list.
/// </summary>
public interface IUserOrganizations
{
    Task<IReadOnlyList<UserOrganization>> ListActiveAsync(Guid userId, CancellationToken cancellationToken);
}
