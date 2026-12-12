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
    private readonly IFileStorage _storage;

    public AudioController(ITtsService tts, IAudioUrlSigner urlSigner, IFileStorage storage)
    {
        _tts = tts;
        _urlSigner = urlSigner;
        _storage = storage;
    }

    /// <summary>
    /// Hafta 8: Çevrimdışı indirme paketindeki ses parçasını iletir. Bağlantı indirme paketi uç noktasının
    /// verdiği süreli ve imzalı adrestir; telefon dosyayı Authorization başlığı göndermeden indirir.
    /// </summary>
    [HttpGet("files")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> StreamFile(
        [FromQuery] string? key,
        [FromQuery] long? expires,
        [FromQuery] string? sig,
        CancellationToken ct)
    {
        // Yalnızca ses klasöründeki dosyalar sunulur (imza yanında ikinci bir koruma)
        if (string.IsNullOrWhiteSpace(key) || expires is null || !key.StartsWith("audio/", StringComparison.Ordinal) ||
            !_urlSigner.IsValidFile(key, expires.Value, sig))
            throw new NotFoundException("Ses dosyası bulunamadı veya bağlantının süresi doldu.");

        Stream stream;
        try { stream = await _storage.OpenReadAsync(key, ct); }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or UnauthorizedAccessException)
        {
            throw new NotFoundException("Ses dosyası bulunamadı.");
        }

        var contentType = key.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ? "audio/wav" : "audio/mpeg";
        return File(stream, contentType, enableRangeProcessing: true);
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
