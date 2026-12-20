namespace LearnJwt.Api.Entities;

/// <summary>A customer organisation. Every user belongs to exactly one tenant.</summary>
public class Tenant
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; }

    public ICollection<User> Users { get; set; } = [];
}
