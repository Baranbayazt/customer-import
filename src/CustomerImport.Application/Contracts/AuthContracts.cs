using System.ComponentModel.DataAnnotations;

namespace CustomerImport.Application.Contracts;

public sealed record LoginRequest(
    [property: Required, MaxLength(100)] string Username,
    [property: Required, MaxLength(200)] string Password);

public sealed record LoginResponse(string AccessToken, string TokenType, int ExpiresIn);
