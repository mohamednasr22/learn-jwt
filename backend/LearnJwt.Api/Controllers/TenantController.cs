using LearnJwt.Api.Auth;
using LearnJwt.Api.Contracts;
using LearnJwt.Api.Data;
using LearnJwt.Api.Entities;
using LearnJwt.Api.Errors;
using LearnJwt.Api.MultiTenancy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LearnJwt.Api.Controllers;

/// <summary>
/// The signed-in user's own tenant and its members. Users are not an ITenantEntity (login has to
/// find them before any tenant is known), so these queries filter by tenant explicitly.
/// </summary>
[ApiController]
[Route("api/tenant")]
public sealed class TenantController(
    AppDbContext db,
    UserManager<User> userManager,
    ITenantContext tenant,
    TimeProvider time) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Current(CancellationToken ct)
    {
        var tenantId = tenant.RequiredTenantId;
        var current = await db.Tenants.AsNoTracking().FirstAsync(t => t.Id == tenantId, ct);
        return Ok(new
        {
            current.Id,
            current.Name,
            current.CreatedAt,
            members = await db.Users.CountAsync(u => u.TenantId == tenantId, ct),
            notes = await db.Notes.CountAsync(ct) // already filtered to this tenant
        });
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("users")]
    public async Task<IActionResult> Users(CancellationToken ct)
    {
        var tenantId = tenant.RequiredTenantId;
        var users = await db.Users.AsNoTracking()
            .Where(u => u.TenantId == tenantId)
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.FullName,
                u.IsActive,
                roles = db.UserRoles.Where(ur => ur.UserId == u.Id)
                    .Join(db.Roles, ur => ur.RoleId, r => r.Id, (_, r) => r.Name)
                    .ToList()
            })
            .ToListAsync(ct);
        return Ok(users);
    }

    /// <summary>A tenant Admin adds a member; the new user always lands in the Admin's tenant.</summary>
    [Authorize(Roles = Roles.Admin)]
    [HttpPost("users")]
    public async Task<IActionResult> AddUser(AddTenantUserRequest request, CancellationToken ct)
    {
        if (await userManager.FindByEmailAsync(request.Email) is not null)
            throw new ConflictException("An account with this email already exists.");

        var user = new User
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName,
            IsActive = true,
            CreatedAt = time.GetUtcNow().UtcDateTime,
            TenantId = tenant.RequiredTenantId // from the token, never from the request body
        };

        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
            throw new BadRequestException(string.Join(" ", created.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(user, request.Role);
        return StatusCode(StatusCodes.Status201Created,
            new { user.Id, user.Email, user.FullName, user.IsActive, roles = new[] { request.Role } });
    }
}
