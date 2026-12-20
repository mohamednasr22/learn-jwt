using System.Security.Cryptography;
using System.Text;
using LearnJwt.Api.Data;
using LearnJwt.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LearnJwt.Api.Auth;

public interface IRefreshTokenService
{
    Task<string> GenerateAsync(string userId, CancellationToken ct = default);
    Task<string?> ValidateAndGetUserIdAsync(string token, CancellationToken ct = default);
    Task RevokeAsync(string token, CancellationToken ct = default);
    Task RevokeAllForUserAsync(string userId, CancellationToken ct = default);
}

/// <summary>
/// Refresh tokens are opaque random strings kept in the database, so they can be revoked
/// (logout, rotation, deactivated account). Only their SHA-256 hash is stored: a leaked
/// database does not hand out working tokens.
/// </summary>
public sealed class RefreshTokenService(
    AppDbContext dbContext,
    IOptions<JwtSettings> jwtOptions,
    TimeProvider time)
    : IRefreshTokenService
{
    private readonly JwtSettings _settings = jwtOptions.Value;

    public async Task<string> GenerateAsync(string userId, CancellationToken ct = default)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var now = time.GetUtcNow().UtcDateTime;

        dbContext.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            TokenHash = Hash(token),
            UserId = userId,
            CreatedAt = now,
            ExpiresAt = now.AddDays(_settings.RefreshTokenExpirationDays),
            IsRevoked = false
        });

        await dbContext.SaveChangesAsync(ct);
        return token;
    }

    public async Task<string?> ValidateAndGetUserIdAsync(string token, CancellationToken ct = default)
    {
        var hash = Hash(token);
        var refreshToken = await dbContext.RefreshTokens
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (refreshToken is null || refreshToken.IsRevoked)
            return null;

        if (refreshToken.ExpiresAt < time.GetUtcNow().UtcDateTime)
            return null;

        return refreshToken.UserId;
    }

    public async Task RevokeAsync(string token, CancellationToken ct = default)
    {
        var hash = Hash(token);
        var refreshToken = await dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (refreshToken is null || refreshToken.IsRevoked)
            return;

        refreshToken.IsRevoked = true;
        refreshToken.RevokedAt = time.GetUtcNow().UtcDateTime;
        await dbContext.SaveChangesAsync(ct);
    }

    public async Task RevokeAllForUserAsync(string userId, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await dbContext.RefreshTokens
            .Where(t => t.UserId == userId && !t.IsRevoked)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.IsRevoked, true)
                .SetProperty(t => t.RevokedAt, now), ct);
    }

    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
