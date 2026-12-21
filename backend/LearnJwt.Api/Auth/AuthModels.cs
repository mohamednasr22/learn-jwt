namespace LearnJwt.Api.Auth;

public static class Roles
{
    public const string Admin = "Admin";
    public const string User = "User";

    public static readonly string[] All = [Admin, User];
}

/// <summary>Claim names written into the access token. Inbound claim mapping is off, so these
/// are also the claim types the API reads back (User.FindFirst("sub"), [Authorize(Roles = ...)]).</summary>
public static class AppClaimTypes
{
    public const string Subject = "sub";
    public const string Email = "email";
    public const string Name = "name";
    public const string Role = "role";

    /// <summary>The tenant the user belongs to. Every tenant-owned query is filtered by it.</summary>
    public const string TenantId = "tenant_id";
}

public sealed record AuthenticatedUser(
    string Id,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles,
    Guid TenantId,
    string TenantName);

public sealed record AccessToken(string Token, DateTime ExpiresAt);

/// <summary>Returned by login, register and refresh-token.</summary>
public sealed record LoginResponse(
    string AccessToken,
    string RefreshToken,
    DateTime ExpiresAt,
    AuthenticatedUser User,
    string TokenType = "Bearer");
