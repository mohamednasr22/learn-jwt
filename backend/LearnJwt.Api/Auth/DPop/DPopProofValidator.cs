using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace LearnJwt.Api.Auth.DPop;

public sealed record DPopProofResult(bool IsValid, string? JwkThumbprint = null, string? Error = null);

public interface IDPopProofValidator
{
    DPopProofResult Validate(string proof, string httpMethod, string httpUri, string? accessToken = null);
}

/// <summary>
/// Validates DPoP proof JWTs per RFC 9449.
/// A DPoP proof is a self-signed JWT the client creates for every request, proving it
/// holds the private key that matches the public key bound to the access token.
/// </summary>
public sealed class DPopProofValidator(TimeProvider time) : IDPopProofValidator
{
    private static readonly TimeSpan MaxClockSkew = TimeSpan.FromSeconds(60);
    private static readonly string[] AllowedAlgorithms = [SecurityAlgorithms.EcdsaSha256];

    public DPopProofResult Validate(
        string proof, string httpMethod, string httpUri, string? accessToken = null)
    {
        try
        {
            return ValidateCore(proof, httpMethod, httpUri, accessToken);
        }
        catch (SecurityTokenValidationException)
        {
            return Fail("DPoP proof signature is invalid.");
        }
        catch (Exception ex) when (ex is JsonException or FormatException or ArgumentException)
        {
            return Fail($"Malformed DPoP proof: {ex.Message}");
        }
    }

    private DPopProofResult ValidateCore(
        string proof, string httpMethod, string httpUri, string? accessToken)
    {
        var parts = proof.Split('.');
        if (parts.Length != 3)
            return Fail("DPoP proof is not a valid JWT (expected 3 parts).");

        // --- Parse the JOSE header to get typ, alg, jwk ---
        var headerJson = Encoding.UTF8.GetString(Base64UrlEncoder.DecodeBytes(parts[0]));
        using var headerDoc = JsonDocument.Parse(headerJson);
        var header = headerDoc.RootElement;

        if (!header.TryGetProperty("typ", out var typ) ||
            !string.Equals(typ.GetString(), "dpop+jwt", StringComparison.OrdinalIgnoreCase))
            return Fail("DPoP proof typ must be 'dpop+jwt'.");

        if (!header.TryGetProperty("alg", out var alg) ||
            !AllowedAlgorithms.Contains(alg.GetString()))
            return Fail($"DPoP proof alg must be one of: {string.Join(", ", AllowedAlgorithms)}.");

        if (!header.TryGetProperty("jwk", out var jwkElement))
            return Fail("DPoP proof must contain a 'jwk' header parameter.");

        var jwk = new JsonWebKey(jwkElement.GetRawText());

        if (jwk.HasPrivateKey)
            return Fail("DPoP proof JWK must not contain a private key.");

        // --- Verify the signature using the embedded public key ---
        var handler = new JwtSecurityTokenHandler();
        handler.ValidateToken(proof, new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = false,
            IssuerSigningKey = jwk,
            ValidAlgorithms = AllowedAlgorithms,
        }, out _);

        // --- Read the validated payload ---
        var jwt = handler.ReadJwtToken(proof);

        var jti = jwt.Id;
        if (string.IsNullOrEmpty(jti))
            return Fail("DPoP proof must contain a 'jti' claim.");

        if (!TryGetString(jwt.Payload, "htm", out var htm))
            return Fail("DPoP proof must contain an 'htm' claim.");
        if (!TryGetString(jwt.Payload, "htu", out var htu))
            return Fail("DPoP proof must contain an 'htu' claim.");
        if (!jwt.Payload.TryGetValue("iat", out var iatObj) || iatObj is not long and not int)
            return Fail("DPoP proof must contain an 'iat' claim.");
        var iat = Convert.ToInt64(iatObj);

        // --- htm must match the HTTP method ---
        if (!string.Equals(htm, httpMethod, StringComparison.OrdinalIgnoreCase))
            return Fail($"DPoP 'htm' mismatch: expected '{httpMethod}', got '{htm}'.");

        // --- htu must match scheme + authority + path (no query or fragment) ---
        if (!Uri.TryCreate(htu, UriKind.Absolute, out var htuUri) ||
            !Uri.TryCreate(httpUri, UriKind.Absolute, out var requestUri))
            return Fail("DPoP 'htu' or request URI is not a valid absolute URI.");

        var normHtu = $"{htuUri.Scheme}://{htuUri.Authority}{htuUri.AbsolutePath}";
        var normReq = $"{requestUri.Scheme}://{requestUri.Authority}{requestUri.AbsolutePath}";
        if (!string.Equals(normHtu, normReq, StringComparison.OrdinalIgnoreCase))
            return Fail("DPoP 'htu' does not match the request URI.");

        // --- iat must be recent ---
        var issuedAt = DateTimeOffset.FromUnixTimeSeconds(iat);
        var now = time.GetUtcNow();

        if (Math.Abs((now - issuedAt).TotalSeconds) > MaxClockSkew.TotalSeconds)
            return Fail("DPoP proof 'iat' is too far from the current time.");

        // --- ath (access-token hash) is required when an access token is present ---
        if (accessToken is not null)
        {
            if (!TryGetString(jwt.Payload, "ath", out var ath))
                return Fail("DPoP proof must contain an 'ath' claim when used with an access token.");

            var expectedAth = Base64UrlEncoder.Encode(
                SHA256.HashData(Encoding.ASCII.GetBytes(accessToken)));

            if (!string.Equals(ath, expectedAth, StringComparison.Ordinal))
                return Fail("DPoP 'ath' does not match the access token hash.");
        }

        // --- Compute the JWK thumbprint (RFC 7638) for token binding ---
        var thumbprint = Base64UrlEncoder.Encode(jwk.ComputeJwkThumbprint());

        return new DPopProofResult(true, JwkThumbprint: thumbprint);
    }

    private static DPopProofResult Fail(string error) => new(false, Error: error);

    private static bool TryGetString(JwtPayload payload, string key, out string value)
    {
        value = string.Empty;
        if (!payload.TryGetValue(key, out var obj) || obj is not string s || string.IsNullOrEmpty(s))
            return false;
        value = s;
        return true;
    }
}
