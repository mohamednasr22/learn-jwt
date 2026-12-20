using LearnJwt.Api.Auth;
using Microsoft.AspNetCore.Mvc;

namespace LearnJwt.Api.Controllers;

/// <summary>No [Authorize] needed: the fallback policy already requires a signed-in user.</summary>
[ApiController]
[Route("api/users")]
public sealed class UsersController : ControllerBase
{
    /// <summary>Who am I, read straight from the validated token's claims.</summary>
    [HttpGet("me")]
    public IActionResult Me()
    {
        var exp = User.FindFirst("exp")?.Value;
        return Ok(new
        {
            id = User.FindFirst(AppClaimTypes.Subject)?.Value,
            email = User.FindFirst(AppClaimTypes.Email)?.Value,
            fullName = User.Identity?.Name,
            roles = User.FindAll(AppClaimTypes.Role).Select(c => c.Value),
            tenantId = User.FindFirst(AppClaimTypes.TenantId)?.Value,
            tokenExpiresAt = exp is null ? (DateTimeOffset?)null : DateTimeOffset.FromUnixTimeSeconds(long.Parse(exp))
        });
    }
}
