using System.Text;
using System.Text.Json;
using LearnJwt.Api.Auth;
using LearnJwt.Api.Auth.DPop;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace LearnJwt.Api.Extensions;

public static class JwtAuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var section = configuration.GetSection(JwtSettings.SectionName);
        var jwtSettings = section.Get<JwtSettings>()
            ?? throw new InvalidOperationException("JWT settings are not configured.");

        if (Encoding.UTF8.GetByteCount(jwtSettings.SecretKey) < 32)
            throw new InvalidOperationException(
                "Jwt:SecretKey must be at least 32 bytes (256 bits) for HMAC-SHA256.");

        services.Configure<JwtSettings>(section);

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(options =>
            {
                // Keep claim names as written in the token ("sub", "role", ...) instead of
                // mapping them to long ClaimTypes URIs.
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtSettings.SecretKey)),
                    ValidateLifetime = true,
                    // Default is 5 minutes of tolerance; zero makes expiry exact.
                    ClockSkew = TimeSpan.Zero,
                    NameClaimType = AppClaimTypes.Name,
                    RoleClaimType = AppClaimTypes.Role
                };

                options.Events = new JwtBearerEvents
                {
                    // Accept both "Bearer <token>" and "DPoP <token>" authorization schemes.
                    OnMessageReceived = ctx =>
                    {
                        var auth = ctx.Request.Headers.Authorization.FirstOrDefault();
                        if (auth?.StartsWith("DPoP ", StringComparison.OrdinalIgnoreCase) is true)
                        {
                            ctx.Token = auth["DPoP ".Length..];
                            ctx.HttpContext.Items["DPoP:Scheme"] = true;
                        }
                        return Task.CompletedTask;
                    },

                    // After the JWT is validated, enforce the DPoP binding: if the token has
                    // cnf.jkt the request must carry a valid DPoP proof from the same key.
                    OnTokenValidated = ctx =>
                    {
                        var cnfClaim = ctx.Principal?.FindFirst("cnf")?.Value;
                        if (cnfClaim is null) return Task.CompletedTask;

                        string? expectedJkt;
                        try
                        {
                            using var doc = JsonDocument.Parse(cnfClaim);
                            expectedJkt = doc.RootElement.GetProperty("jkt").GetString();
                        }
                        catch
                        {
                            ctx.Fail("Access token has a malformed 'cnf' claim.");
                            return Task.CompletedTask;
                        }

                        if (ctx.HttpContext.Items["DPoP:Scheme"] is not true)
                        {
                            ctx.Fail("This access token is DPoP-bound; use 'Authorization: DPoP <token>'.");
                            return Task.CompletedTask;
                        }

                        var proof = ctx.Request.Headers["DPoP"].FirstOrDefault();
                        if (string.IsNullOrEmpty(proof))
                        {
                            ctx.Fail("DPoP-bound token requires a DPoP proof header.");
                            return Task.CompletedTask;
                        }

                        var req = ctx.Request;
                        var requestUri = $"{req.Scheme}://{req.Host}{req.Path}";
                        var authHeader = ctx.Request.Headers.Authorization.FirstOrDefault();
                        var accessToken = authHeader?.StartsWith("DPoP ", StringComparison.OrdinalIgnoreCase) is true
                            ? authHeader["DPoP ".Length..]
                            : authHeader?["Bearer ".Length..];

                        var validator = ctx.HttpContext.RequestServices
                            .GetRequiredService<IDPopProofValidator>();
                        var result = validator.Validate(proof, req.Method, requestUri, accessToken);

                        if (!result.IsValid)
                        {
                            ctx.Fail($"Invalid DPoP proof: {result.Error}");
                            return Task.CompletedTask;
                        }

                        if (!string.Equals(result.JwkThumbprint, expectedJkt, StringComparison.Ordinal))
                        {
                            ctx.Fail("DPoP proof key does not match the token's cnf.jkt binding.");
                            return Task.CompletedTask;
                        }

                        return Task.CompletedTask;
                    },

                    // Lets the client tell "expired, go refresh" apart from "bad token".
                    OnAuthenticationFailed = ctx =>
                    {
                        if (ctx.Exception is SecurityTokenExpiredException)
                            ctx.Response.Headers.Append("X-Token-Expired", "true");
                        return Task.CompletedTask;
                    },
                    OnChallenge = async ctx =>
                    {
                        ctx.HandleResponse();
                        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        ctx.Response.ContentType = "application/problem+json";
                        var detail = !string.IsNullOrEmpty(ctx.ErrorDescription)
                            ? ctx.ErrorDescription
                            : !string.IsNullOrEmpty(ctx.AuthenticateFailure?.Message)
                                ? ctx.AuthenticateFailure.Message
                                : "A valid Bearer or DPoP token is required.";
                        await ctx.Response.WriteAsJsonAsync(new
                        {
                            type = "https://tools.ietf.org/html/rfc7235#section-3.1",
                            title = "Unauthorized",
                            status = 401,
                            detail
                        });
                    },
                    OnForbidden = async ctx =>
                    {
                        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                        ctx.Response.ContentType = "application/problem+json";
                        await ctx.Response.WriteAsJsonAsync(new
                        {
                            type = "https://tools.ietf.org/html/rfc7231#section-6.5.3",
                            title = "Forbidden",
                            status = 403,
                            detail = "You do not have permission to access this resource."
                        });
                    }
                };
            });

        // Deny by default: every endpoint needs a signed-in user WITH a tenant unless it is
        // explicitly marked [AllowAnonymous] (login, register, refresh-token, logout, health).
        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .RequireClaim(AppClaimTypes.TenantId)
                .Build();
        });

        return services;
    }
}
