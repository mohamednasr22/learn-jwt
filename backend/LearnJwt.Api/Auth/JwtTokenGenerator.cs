using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace LearnJwt.Api.Auth;

public interface IJwtTokenGenerator
{
    AccessToken GenerateToken(AuthenticatedUser user);
}

public sealed class JwtTokenGenerator(IOptions<JwtSettings> options, TimeProvider time) : IJwtTokenGenerator
{
    private readonly JwtSettings _settings = options.Value;

    public AccessToken GenerateToken(AuthenticatedUser user)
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
