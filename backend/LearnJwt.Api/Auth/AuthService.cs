using LearnJwt.Api.Contracts;
using LearnJwt.Api.Entities;
using LearnJwt.Api.Errors;
using Microsoft.AspNetCore.Identity;

namespace LearnJwt.Api.Auth;

/// <summary>
/// The four auth flows. Each one that signs a user in returns a fresh access token
/// and a fresh refresh token (<see cref="LoginResponse"/>).
/// </summary>
public sealed class AuthService(
    UserManager<User> userManager,
    SignInManager<User> signInManager,
    IJwtTokenGenerator jwtTokenGenerator,
    IRefreshTokenService refreshTokenService,
    TimeProvider time)
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var user = await userManager.FindByEmailAsync(request.Email)
            ?? throw new BadRequestException("Invalid email or password.");

        // Counts failures and locks the account after Identity's MaxFailedAccessAttempts.
        var result = await signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
            throw new ForbiddenException("Account is locked after too many failed attempts. Try again later.");
        if (!result.Succeeded)
            throw new BadRequestException("Invalid email or password.");

        if (!user.IsActive)
            throw new ForbiddenException("Account is deactivated. Please contact an administrator.");

        return await IssueTokensAsync(user, ct);
    }

    public async Task<LoginResponse> RegisterAsync(RegisterRequest request, CancellationToken ct)
    {
        if (await userManager.FindByEmailAsync(request.Email) is not null)
            throw new ConflictException("An account with this email already exists.");

        var user = new User
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName,
            IsActive = true,
            CreatedAt = time.GetUtcNow().UtcDateTime
        };

        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
            throw new BadRequestException(string.Join(" ", created.Errors.Select(e => e.Description)));

        // Self-registration always gets the least privileged role.
        await userManager.AddToRoleAsync(user, Roles.User);

        return await IssueTokensAsync(user, ct);
    }

    /// <summary>
    /// Rotation: the presented refresh token is revoked and a new pair is issued,
    /// so each refresh token works exactly once.
    /// </summary>
    public async Task<LoginResponse> RefreshAsync(string refreshToken, CancellationToken ct)
    {
        var userId = await refreshTokenService.ValidateAndGetUserIdAsync(refreshToken, ct)
            ?? throw new BadRequestException("Invalid or expired refresh token.");

        var user = await userManager.FindByIdAsync(userId)
            ?? throw new NotFoundException("User not found.");

        if (!user.IsActive)
            throw new ForbiddenException("Account is deactivated.");

        await refreshTokenService.RevokeAsync(refreshToken, ct);

        return await IssueTokensAsync(user, ct);
    }

    /// <summary>
    /// The access token cannot be revoked (it is valid until it expires), so logout revokes
    /// the refresh token: once the short-lived access token runs out the session is over.
    /// </summary>
    public Task LogoutAsync(string refreshToken, CancellationToken ct) =>
        refreshTokenService.RevokeAsync(refreshToken, ct);

    private async Task<LoginResponse> IssueTokensAsync(User user, CancellationToken ct)
    {
        var roles = await userManager.GetRolesAsync(user);
        var authenticatedUser = new AuthenticatedUser(user.Id, user.Email!, user.FullName, roles.ToList().AsReadOnly());

        var accessToken = jwtTokenGenerator.GenerateToken(authenticatedUser);
        var refreshToken = await refreshTokenService.GenerateAsync(user.Id, ct);

        return new LoginResponse(accessToken.Token, refreshToken, accessToken.ExpiresAt, authenticatedUser);
    }
}
