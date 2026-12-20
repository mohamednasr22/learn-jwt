using System.ComponentModel.DataAnnotations;

namespace LearnJwt.Api.Contracts;

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public sealed record RegisterRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    [Required, MaxLength(100)] string FullName);

/// <summary>Body of refresh-token and logout.</summary>
public sealed record RefreshTokenRequest([Required] string Token);
