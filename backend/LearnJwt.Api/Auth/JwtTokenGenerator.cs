using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LearnJwt.Api.Auth;

public interface IJwtTokenGenerator
{
    /// <param name="dpopJkt">JWK thumbprint from a validated DPoP proof; when set the token
    /// gets a <c>cnf.jkt</c> claim that binds it to the client's key pair.</param>
    AccessToken GenerateToken(AuthenticatedUser user, string? dpopJkt = null);
}

public sealed class JwtTokenGenerator(IOptions<JwtSettings> options, TimeProvider time) : IJwtTokenGenerator
{
    private readonly JwtSettings _settings = options.Value;

    public AccessToken GenerateToken(AuthenticatedUser user, string? dpopJkt = null)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(AppClaimTypes.Subject, user.Id),
            new(AppClaimTypes.Email, user.Email),
            new(AppClaimTypes.Name, user.FullName),
            new(AppClaimTypes.TenantId, user.TenantId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };
        claims.AddRange(user.Roles.Select(role => new Claim(AppClaimTypes.Role, role)));

        if (dpopJkt is not null)
            claims.Add(new Claim("cnf", JsonSerializer.Serialize(new { jkt = dpopJkt }),
                JsonClaimValueTypes.Json));

        var now = time.GetUtcNow().UtcDateTime;
        var expiresAt = now.AddMinutes(_settings.AccessTokenExpirationMinutes);

        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials);

        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
