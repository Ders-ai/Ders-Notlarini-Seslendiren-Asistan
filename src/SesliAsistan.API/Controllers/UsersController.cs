using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SesliAsistan.API.Extensions;
using SesliAsistan.Business.DTOs.Auth;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.Controllers;

/// <summary>FG-1: Oturum açmış kullanıcının profil işlemleri.</summary>
[ApiController]
[Route("api/v1/users/me")]
[Authorize(Policy = "StudentOrAdmin")]
[Produces("application/json")]
public class UsersController : ControllerBase
{
    private readonly IUserService _users;
    private readonly INotificationSettingsService _notificationSettings;

    public UsersController(IUserService users, INotificationSettingsService notificationSettings)
    {
        _users = users;
        _notificationSettings = notificationSettings;
    }

    /// <summary>FG-7: Telefon bildirimi tercihlerini getirir (bildirim türü bazında).</summary>
    [HttpGet("notification-settings")]
    [ProducesResponseType<NotificationSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationSettingsDto>> GetNotificationSettings(CancellationToken ct) =>
        Ok(await _notificationSettings.GetAsync(User.GetUserId(), ct));

    /// <summary>FG-7: Bildirim türlerini ayrı ayrı açar / kapatır. Uygulama içi bildirimler etkilenmez.</summary>
    [HttpPut("notification-settings")]
    [ProducesResponseType<NotificationSettingsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<NotificationSettingsDto>> UpdateNotificationSettings(
        NotificationSettingsDto request, CancellationToken ct) =>
        Ok(await _notificationSettings.UpdateAsync(User.GetUserId(), request, ct));

    [HttpGet]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> Get(CancellationToken ct) =>
        Ok(await _users.GetProfileAsync(User.GetUserId(), ct));

    /// <summary>Ad soyad ile varsayılan ses ve oynatma hızı tercihlerini günceller.</summary>
    [HttpPut]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserDto>> Update(UpdateProfileRequest request, CancellationToken ct) =>
        Ok(await _users.UpdateProfileAsync(User.GetUserId(), request, ct));

    /// <summary>Şifre değiştirir; tüm açık oturumlar sonlandırılır.</summary>
    [HttpPut("password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        await _users.ChangePasswordAsync(User.GetUserId(), request, ct);
        return NoContent();
    }

    /// <summary>KVKK kapsamında hesabı siler.</summary>
    [HttpDelete]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(CancellationToken ct)
    {
        await _users.DeleteAccountAsync(User.GetUserId(), ct);
        return NoContent();
    }

    /// <summary>"Paylaşımlarım": kullanıcının kendi paylaşımları (en yeni önce).</summary>
    [HttpGet("shares")]
    [ProducesResponseType<IReadOnlyList<MyShareDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<MyShareDto>>> GetMyShares([FromServices] IProfileQueryService profile, CancellationToken ct) =>
        Ok(await profile.GetMySharesAsync(User.GetUserId(), ct));

    /// <summary>Profil sayaçları: paylaşım, arkadaş ve grup sayısı.</summary>
    [HttpGet("stats")]
    [ProducesResponseType<ProfileStatsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProfileStatsDto>> GetStats([FromServices] IProfileQueryService profile, CancellationToken ct) =>
        Ok(await profile.GetStatsAsync(User.GetUserId(), ct));
}
