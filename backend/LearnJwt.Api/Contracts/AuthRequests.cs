using System.ComponentModel.DataAnnotations;

namespace LearnJwt.Api.Contracts;

public sealed record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

/// <summary>Sign-up: creates the company (tenant) and its first Admin.</summary>
public sealed record RegisterRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    [Required, MaxLength(100)] string FullName,
    [Required, MaxLength(100)] string CompanyName);

/// <summary>Body of refresh-token and logout.</summary>
public sealed record RefreshTokenRequest([Required] string Token);

/// <summary>A tenant Admin adds a member to their own tenant.</summary>
public sealed record AddTenantUserRequest(
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    [Required, MaxLength(100)] string FullName,
    [Required, AllowedValues("Admin", "User")] string Role);

public sealed record CreateNoteRequest(
    [Required, MaxLength(200)] string Title,
    [MaxLength(4000)] string? Body);
