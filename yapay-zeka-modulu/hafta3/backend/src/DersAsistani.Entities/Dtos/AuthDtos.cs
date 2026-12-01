using System.ComponentModel.DataAnnotations;

namespace DersAsistani.Entities.Dtos;

public record RegisterRequest(
    [Required, StringLength(100, MinimumLength = 2)] string FullName,
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(128, MinimumLength = 8)] string Password);

public record LoginRequest(
    [Required, EmailAddress] string Email,
    [Required] string Password);

public record UserDto(Guid Id, string FullName, string Email, IReadOnlyList<string> Roles);

public record AuthResponse(string AccessToken, DateTime ExpiresAt, UserDto User);
