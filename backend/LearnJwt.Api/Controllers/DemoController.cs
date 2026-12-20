using LearnJwt.Api.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LearnJwt.Api.Controllers;

/// <summary>Three endpoints, one per access level, to try the token against.</summary>
[ApiController]
[Route("api/demo")]
public sealed class DemoController(TimeProvider time) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("public")]
    public IActionResult Public() =>
        Ok(new { message = "Anyone can read this, no token needed.", serverTime = time.GetUtcNow() });

    /// <summary>Any signed-in user (fallback policy).</summary>
    [HttpGet("protected")]
    public IActionResult Protected() =>
        Ok(new
        {
            message = $"Hello {User.Identity?.Name}, your token is valid.",
            serverTime = time.GetUtcNow(),
            claims = User.Claims.Select(c => new { c.Type, c.Value })
        });

    [Authorize(Roles = Roles.Admin)]
    [HttpGet("admin")]
    public IActionResult Admin() =>
        Ok(new { message = "Admins only: your token carries the Admin role.", serverTime = time.GetUtcNow() });
}
