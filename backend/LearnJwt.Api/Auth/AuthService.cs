using LearnJwt.Api.Contracts;
using LearnJwt.Api.Data;
using LearnJwt.Api.Entities;
using LearnJwt.Api.Errors;
using Microsoft.AspNetCore.Identity;

namespace LearnJwt.Api.Auth;

/// <summary>
/// The four auth flows. Each one that signs a user in returns a fresh access token
/// and a fresh refresh token (<see cref="LoginResponse"/>).
/// </summary>
public sealed class AuthService(
    AppDbContext db,
    UserManager<User> userManager,
    SignInManager<User> signInManager,
    IJwtTokenGenerator jwtTokenGenerator,
    IRefreshTokenService refreshTokenService,
    TimeProvider time)
{
    public async Task<LoginResponse> LoginAsync(
        LoginRequest request, string? dpopJkt, CancellationToken ct)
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

        return await IssueTokensAsync(user, dpopJkt, ct);
    }

    /// <summary>
    /// Sign-up creates a new tenant (the company) and makes this user its Admin.
    /// Further members are added by that Admin (TenantController), not by self-registration.
    /// </summary>
    public async Task<LoginResponse> RegisterAsync(
        RegisterRequest request, string? dpopJkt, CancellationToken ct)
    {
        if (await userManager.FindByEmailAsync(request.Email) is not null)
            throw new ConflictException("An account with this email already exists.");

        var now = time.GetUtcNow().UtcDateTime;
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        var tenant = new Tenant { Id = Guid.NewGuid(), Name = request.CompanyName.Trim(), CreatedAt = now };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(ct);

        var user = new User
        {
            UserName = request.Email,
            Email = request.Email,
            FullName = request.FullName,
            IsActive = true,
            CreatedAt = now,
            TenantId = tenant.Id
        };

        var created = await userManager.CreateAsync(user, request.Password);
        if (!created.Succeeded)
            throw new BadRequestException(string.Join(" ", created.Errors.Select(e => e.Description)));

        await userManager.AddToRoleAsync(user, Roles.Admin);
        var response = await IssueTokensAsync(user, dpopJkt, ct);

        await transaction.CommitAsync(ct);
        return response;
    }

    /// <summary>
    /// Rotation: the presented refresh token is revoked and a new pair is issued,
    /// so each refresh token works exactly once.
    /// </summary>
    public async Task<LoginResponse> RefreshAsync(
        string refreshToken, string? dpopJkt, CancellationToken ct)
    {
        var userId = await refreshTokenService.ValidateAndGetUserIdAsync(refreshToken, ct)
            ?? throw new BadRequestException("Invalid or expired refresh token.");

        var user = await userManager.FindByIdAsync(userId)
            ?? throw new NotFoundException("User not found.");

        if (!user.IsActive)
            throw new ForbiddenException("Account is deactivated.");

        await refreshTokenService.RevokeAsync(refreshToken, ct);

        return await IssueTokensAsync(user, dpopJkt, ct);
    }

    /// <summary>
    /// The access token cannot be revoked (it is valid until it expires), so logout revokes
    /// the refresh token: once the short-lived access token runs out the session is over.
    /// </summary>
    public Task LogoutAsync(string refreshToken, CancellationToken ct) =>
        refreshTokenService.RevokeAsync(refreshToken, ct);

    private async Task<LoginResponse> IssueTokensAsync(
        User user, string? dpopJkt, CancellationToken ct)
    {
        // Checked on login and on every refresh: deactivating a tenant locks all its users out
        // within one access-token lifetime.
        var tenant = await db.Tenants.FindAsync([user.TenantId], ct);
        if (tenant is null || !tenant.IsActive)
            throw new ForbiddenException("This organisation's account is deactivated.");

        var roles = await userManager.GetRolesAsync(user);
        var authenticatedUser = new AuthenticatedUser(
            user.Id, user.Email!, user.FullName, roles.ToList().AsReadOnly(), tenant.Id, tenant.Name);

        var accessToken = jwtTokenGenerator.GenerateToken(authenticatedUser, dpopJkt);
        var refreshToken = await refreshTokenService.GenerateAsync(user.Id, ct);

        var tokenType = dpopJkt is not null ? "DPoP" : "Bearer";
        return new LoginResponse(accessToken.Token, refreshToken, accessToken.ExpiresAt,
            authenticatedUser, tokenType);
    }
}
