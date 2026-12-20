using Microsoft.AspNetCore.Identity;

namespace LearnJwt.Api.Entities;

public class User : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public Guid TenantId { get; set; }
    public Tenant Tenant { get; set; } = null!;

    public ICollection<RefreshToken> RefreshTokens { get; set; } = [];
}
