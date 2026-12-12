using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SesliAsistan.API.Extensions;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.YapayZeka.Hafta7.Ses;
using SesliAsistan.YapayZeka.Hafta8.Cevrimdisi;
using SesliAsistan.YapayZeka.Hafta8.Vurgulama;

namespace SesliAsistan.API.Controllers;

/// <summary>İndirme paketindeki ses parçası. Biçim mobil uygulamanın OfflinePart tipiyle aynıdır.</summary>
public record OfflinePartDto(int Index, string Url, string FileName, string ContentType, long SizeBytes, string Sha256,
    int DurationMs, SesZamanlamasi? Timing);

/// <summary>Çevrimdışı dinleme paketi (manifest). Biçim mobil uygulamanın OfflineManifest tipiyle aynıdır.</summary>
public record OfflineManifestDto(int Version, string Key, string Title, long SizeBytes, double SizeMb, int DurationMs, int Minutes,
    IReadOnlyList<OfflinePartDto> Parts);

/// <summary>Paket henüz hazır değilken (202) dönen durum.</summary>
public record OfflinePendingDto(string Status, int ReadyParts, int TotalParts, string Message);

/// <summary>
/// Hafta 8 (FG-9): Seslerin cihaza indirilerek çevrimdışı dinlenmesi ve okunan cümlenin vurgulanması.
/// Ses parçaları, cümle zamanlamaları ve SHA-256 doğrulamalı indirme paketi yapay zekâ modülünden (Hafta 8) gelir.
/// </summary>
[ApiController]
[Authorize(Policy = "StudentOrAdmin")]
[Produces("application/json")]
public partial class OfflineAudioController : ControllerBase
{
    /// <summary>Paket isteği, parçaların üretimini en fazla bu kadar bekler; bitmezse 202 döner.</summary>
    public static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(25);

    /// <summary>Çevrimdışı paket 1.0 hızında üretilir; hız oynatıcıda uygulanır.</summary>
    private const decimal PackageSpeed = 1.0m;

    private readonly IDocumentService _documents;
    private readonly IParcaliSesServisi _parts;
    private readonly IIndirmePaketiServisi _packages;
    private readonly ICumleZamanlamaDeposu _timings;
    private readonly IAudioUrlSigner _urlSigner;
    private readonly TtsOptions _tts;

    public OfflineAudioController(
        IDocumentService documents,
        IParcaliSesServisi parts,
        IIndirmePaketiServisi packages,
        ICumleZamanlamaDeposu timings,
        IAudioUrlSigner urlSigner,
        IOptions<TtsOptions> tts)
    {
        _documents = documents;
        _parts = parts;
        _packages = packages;
        _timings = timings;
        _urlSigner = urlSigner;
        _tts = tts.Value;
    }

    /// <summary>
    /// Bölümün çevrimdışı dinleme paketi: her ses parçası için imzalı indirme bağlantısı, boyut, SHA-256 ve cümle
    /// zamanlaması. Parçalar henüz üretiliyorsa 202 döner; istemci birkaç saniye sonra tekrar ister.
    /// </summary>
    [HttpGet("api/v1/documents/{id:guid}/sections/{sectionId:guid}/audio/download")]
    [ProducesResponseType<OfflineManifestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<OfflinePendingDto>(StatusCodes.Status202Accepted)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Download(Guid id, Guid sectionId, [FromQuery] string? voice, CancellationToken ct)
    {
        var section = await _documents.GetSectionAsync(User.GetUserId(), id, sectionId, ct);
        if (string.IsNullOrWhiteSpace(section.Content))
            throw new BusinessValidationException("sectionId", "Bölümde seslendirilecek metin yok.");

        var state = await _parts.BaslatAsync(section.Content, SafeVoice(voice), PackageSpeed, ct);
        if (!state.TumuHazir && !state.HataVar)
            await Task.WhenAny(_parts.BitmesiniBekleAsync(state.Anahtar), Task.Delay(MaxWait, ct));

        var result = await _packages.OlusturAsync(state.Anahtar, section.Title, ct);
        if (result is { Durum: PaketDurumu.Hazir, Paket: { } package })
            return Ok(ToDto(package));

        // Hatalı parçalar yeniden kuyruğa alınır; istemci kısa süre sonra tekrar sorar
        var current = result.Durum == PaketDurumu.ParcaHatali ? _parts.YenidenDene(state.Anahtar) : _parts.Durum(state.Anahtar);
        current ??= state;
        Response.Headers.RetryAfter = "3";
        return Accepted(new OfflinePendingDto(
            "generating",
            current.Parcalar.Count(p => p.Durum == ParcaDurumu.Hazir),
            current.Parcalar.Count,
            result.Mesaj ?? "Ses parçaları hâlâ üretiliyor."));
    }

    /// <summary>
    /// Okunan cümlenin vurgulanması için bir ses parçasının cümle zamanlaması (Azure kelime sınırlarından ya da ses
    /// süresinden tahmin). Parça henüz üretilmediyse 404 döner.
    /// </summary>
    [HttpGet("api/v1/documents/{id:guid}/sections/{sectionId:guid}/audio/parts/{index:int}/timing")]
    [ProducesResponseType<SesZamanlamasi>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<SesZamanlamasi>> Timing(Guid id, Guid sectionId, int index, [FromQuery] string? voice, CancellationToken ct)
    {
        var section = await _documents.GetSectionAsync(User.GetUserId(), id, sectionId, ct);
        var key = ParcaliSesServisi.AnahtarUret(section.Content ?? "", SafeVoice(voice), PackageSpeed);
        return _timings.Zamanlama(key, index) is { } timing
            ? Ok(timing)
            : throw new NotFoundException("Bu parça için cümle zamanlaması henüz hazır değil.");
    }

    private OfflineManifestDto ToDto(IndirmePaketi p) => new(
        p.Surum, p.Anahtar, p.Baslik, p.ToplamBoyut, p.BoyutMb, p.ToplamSureMs, p.Dakika,
        p.Parcalar.OrderBy(x => x.Sira)
            .Select(x => new OfflinePartDto(x.Sira, _urlSigner.CreateFileUrl(x.DepoAnahtari), x.DosyaAdi, x.IcerikTuru,
                x.Boyut, x.Sha256, x.SureMs, x.Zamanlama))
            .ToList());

    private string SafeVoice(string? voice)
    {
        if (string.IsNullOrWhiteSpace(voice)) return _tts.DefaultVoice;
        var v = voice.Trim();
        return VoicePattern().IsMatch(v) ? v : throw new BusinessValidationException("voice", "Geçersiz ses adı.");
    }

    [GeneratedRegex("^[A-Za-z]{2,3}-[A-Za-z]{2,4}-[A-Za-z0-9-]{1,40}$")]
    private static partial Regex VoicePattern();
}
