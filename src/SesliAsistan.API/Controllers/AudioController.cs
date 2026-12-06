using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.Controllers;

/// <summary>FG-3: Üretilmiş ses dosyalarının akış (stream) olarak istemciye iletilmesi.</summary>
[ApiController]
[Route("api/v1/audio")]
public class AudioController : ControllerBase
{
    private readonly ITtsService _tts;
    private readonly IAudioUrlSigner _urlSigner;

    public AudioController(ITtsService tts, IAudioUrlSigner urlSigner)
    {
        _tts = tts;
        _urlSigner = urlSigner;
    }

    /// <summary>
    /// Ses dosyasını akış olarak iletir. HTTP Range desteği ile oynatıcıda ileri-geri sarma yapılabilir.
    /// Oynatıcılar Authorization başlığı gönderemediği için istek, seslendirme uç noktalarının döndürdüğü
    /// süreli ve imzalı bağlantıyla (expires + sig) yapılır; imzası geçersiz veya süresi dolmuş bağlantıya 404 döner.
    /// </summary>
    [HttpGet("{audioId:guid}")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status206PartialContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> StreamAudio(
        Guid audioId,
        [FromQuery] long? expires,
        [FromQuery] string? sig,
        CancellationToken ct)
    {
        if (expires is null || !_urlSigner.IsValid(audioId, expires.Value, sig))
            throw new NotFoundException("Ses kaydı bulunamadı veya bağlantının süresi doldu.");

        var (stream, contentType, _) = await _tts.GetAudioStreamAsync(audioId, ct);
        return File(stream, contentType, enableRangeProcessing: true);
    }
}
