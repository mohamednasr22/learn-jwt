using LearnJwt.Api.Auth;
using LearnJwt.Api.Auth.DPop;
using LearnJwt.Api.Contracts;
using LearnJwt.Api.Errors;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnJwt.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(AuthService auth, IDPopProofValidator dpopValidator) : ControllerBase
{
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("login")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct) =>
        Ok(await auth.LoginAsync(request, ValidateDPopIfPresent(), ct));

    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [HttpPost("register")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<LoginResponse>> Register(RegisterRequest request, CancellationToken ct) =>
        StatusCode(StatusCodes.Status201Created, await auth.RegisterAsync(request, ValidateDPopIfPresent(), ct));

    /// <summary>Exchanges a refresh token for a new access token + refresh token pair.</summary>
    [HttpPost("refresh-token")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<LoginResponse>> RefreshToken(RefreshTokenRequest request, CancellationToken ct) =>
        Ok(await auth.RefreshAsync(request.Token, ValidateDPopIfPresent(), ct));

    /// <summary>Revokes the refresh token. Anonymous: the access token may already be expired.</summary>
    [HttpPost("logout")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(RefreshTokenRequest request, CancellationToken ct)
    {
        await auth.LogoutAsync(request.Token, ct);
        return NoContent();
    }

    /// <summary>
    /// If the client sent a DPoP proof header, validate it and return the JWK thumbprint
    /// so the access token can be bound to the client's key pair.
    /// </summary>
    private string? ValidateDPopIfPresent()
    {
        var proof = Request.Headers["DPoP"].FirstOrDefault();
        if (string.IsNullOrEmpty(proof))
            return null;

        var requestUri = $"{Request.Scheme}://{Request.Host}{Request.Path}";
        var result = dpopValidator.Validate(proof, Request.Method, requestUri);
        if (!result.IsValid)
            throw new BadRequestException($"Invalid DPoP proof: {result.Error}");

        return result.JwkThumbprint;
    }
}
