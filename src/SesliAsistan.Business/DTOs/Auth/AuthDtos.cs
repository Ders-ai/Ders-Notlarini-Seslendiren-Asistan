namespace SesliAsistan.Business.DTOs.Auth;

public record RegisterRequest(string Email, string Password, string FullName);

public record LoginRequest(string Email, string Password);

public record RefreshTokenRequest(string RefreshToken);

/// <summary>
/// Çıkış isteği. DeviceToken verilirse (telefonun Expo bildirim anahtarı) o cihazın kaydı da silinir;
/// böylece çıkış yapılan telefona bildirim gitmez. Alan isteğe bağlıdır, eski istemciler etkilenmez.
/// </summary>
public record LogoutRequest(string RefreshToken, string? DeviceToken = null);

public record UserDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    string PreferredVoice,
    decimal PlaybackSpeed,
    DateTime CreatedAt);

public record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresAt,
    string RefreshToken,
    UserDto User);

public record UpdateProfileRequest(string FullName, string PreferredVoice, decimal PlaybackSpeed);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public record ForgotPasswordRequest(string Email);

public record ResetPasswordRequest(string Email, string Code, string NewPassword);
