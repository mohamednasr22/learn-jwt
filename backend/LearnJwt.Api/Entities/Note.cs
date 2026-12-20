using LearnJwt.Api.MultiTenancy;

namespace LearnJwt.Api.Entities;

/// <summary>
/// Sample tenant-owned data. Copy this shape for real entities: implement ITenantEntity and
/// nothing else; the DbContext adds the filter and fills TenantId on insert.
/// </summary>
public class Note : ITenantEntity
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Body { get; set; }
    public string CreatedByUserId { get; set; } = string.Empty;
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
