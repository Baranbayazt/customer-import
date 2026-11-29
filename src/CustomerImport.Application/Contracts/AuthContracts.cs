using System.ComponentModel.DataAnnotations;

namespace CustomerImport.Application.Contracts;

public sealed record LoginRequest(
    [Required, MaxLength(100)] string Username,
    [Required, MaxLength(200)] string Password);

public sealed record LoginResponse(string AccessToken, string TokenType, int ExpiresIn);
