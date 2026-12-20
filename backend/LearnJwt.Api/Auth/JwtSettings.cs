namespace LearnJwt.Api.Auth;

/// <summary>Bound from the "Jwt" section of appsettings.</summary>
public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    public string Issuer { get; init; } = string.Empty;
    public string Audience { get; init; } = string.Empty;

    /// <summary>HMAC-SHA256 signing key. Must be at least 32 bytes (256 bits).</summary>
    public string SecretKey { get; init; } = string.Empty;

    /// <summary>Short-lived: the client renews it with the refresh token.</summary>
    public int AccessTokenExpirationMinutes { get; init; } = 15;

    public int RefreshTokenExpirationDays { get; init; } = 7;
}
