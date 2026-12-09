using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SesliAsistan.API.Extensions;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.Controllers;

/// <summary>
/// FG-7: Telefon bildirimi için cihaz kaydı. Uygulama açılışta bildirim izni alındıktan sonra Expo push anahtarını
/// kaydeder; çıkış yapılırken cihaz kaydını siler, böylece hesaptan çıkılan telefona bildirim gitmez.
/// </summary>
[ApiController]
[Route("api/v1/devices")]
[Authorize(Policy = "StudentOrAdmin")]
[Produces("application/json")]
public class DevicesController : ControllerBase
{
    private readonly IDeviceService _devices;

    public DevicesController(IDeviceService devices) => _devices = devices;

    /// <summary>Cihazın bildirim anahtarını kaydeder (aynı anahtar varsa bu hesaba aktarılır).</summary>
    [HttpPost]
    [ProducesResponseType<DeviceDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<DeviceDto>> Register(RegisterDeviceRequest request, CancellationToken ct) =>
        Ok(await _devices.RegisterAsync(User.GetUserId(), request, ct));

    /// <summary>Cihaz kaydını siler (çıkış yapılırken).</summary>
    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        await _devices.RemoveAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}
