using LearnJwt.Api.Auth;
using LearnJwt.Api.Errors;

namespace LearnJwt.Api.MultiTenancy;

/// <summary>Marks an entity as owned by one tenant. AppDbContext filters and stamps it automatically.</summary>
public interface ITenantEntity
{
    Guid TenantId { get; set; }
}

/// <summary>The tenant of the current request.</summary>
public interface ITenantContext
{
    /// <summary>Null when there is no signed-in user (login, register, seeding, background work).</summary>
    Guid? TenantId { get; }

    /// <summary>The tenant, or 403 when the request has none.</summary>
    Guid RequiredTenantId { get; }
}

/// <summary>
/// Reads the tenant from the "tenant_id" claim of the validated JWT. The claim is signed, so a
/// client cannot switch tenants by editing it; it can only change by signing in again.
/// </summary>
public sealed class ClaimsTenantContext(IHttpContextAccessor accessor) : ITenantContext
{
    public Guid? TenantId =>
        Guid.TryParse(accessor.HttpContext?.User.FindFirst(AppClaimTypes.TenantId)?.Value, out var id) ? id : null;

    public Guid RequiredTenantId =>
        TenantId ?? throw new ForbiddenException("The access token carries no tenant.");
}
