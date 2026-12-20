namespace LearnJwt.Api.Entities;

public class RefreshToken
{
    public Guid Id { get; set; }

    /// <summary>SHA-256 (hex) of the token the client holds. The token itself is never stored.</summary>
    public string TokenHash { get; set; } = string.Empty;

    public string UserId { get; set; } = string.Empty;
    public User User { get; set; } = null!;

    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public bool IsRevoked { get; set; }
    public DateTime? RevokedAt { get; set; }
}
