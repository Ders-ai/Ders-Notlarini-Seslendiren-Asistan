using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

public class TtsService : ITtsService
{
    private static readonly IReadOnlyList<VoiceDto> SupportedVoices =
    [
        new("tr-TR-EmelNeural", "Emel (Doğal Türkçe Kadın)", "Female", "tr-TR"),
        new("tr-TR-AhmetNeural", "Ahmet (Doğal Türkçe Erkek)", "Male", "tr-TR")
    ];

    /// <summary>Uzun bölümlerde aynı anda en fazla bu kadar parça sentezlenir (dış servis sınırını aşmamak için).</summary>
    public const int MaxParallelSynthesis = 3;

    private readonly IAudioAssetRepository _audioAssets;
    private readonly IDocumentRepository _documents;
    private readonly IGenericRepository<DocumentSection> _sections;
    private readonly ISummaryRepository _summaries;
    private readonly ITtsProvider _ttsProvider;
    private readonly IFileStorage _storage;
    private readonly IUnitOfWork _uow;
    private readonly TtsOptions _options;
    private readonly ILogger<TtsService> _logger;
    private readonly IAudioUrlSigner _urlSigner;
    private readonly ISharedContentAccess? _sharedAccess;
    private readonly IAudioPartQueue? _partQueue;

    public TtsService(
        IAudioAssetRepository audioAssets,
        IDocumentRepository documents,
        IGenericRepository<DocumentSection> sections,
        ISummaryRepository summaries,
        ITtsProvider ttsProvider,
        IFileStorage storage,
        IUnitOfWork uow,
        IOptions<TtsOptions> options,
        ILogger<TtsService> logger,
        IAudioUrlSigner urlSigner,
        ISharedContentAccess? sharedAccess = null,
        IAudioPartQueue? partQueue = null)
    {
        _audioAssets = audioAssets;
        _documents = documents;
        _sections = sections;
        _summaries = summaries;
        _ttsProvider = ttsProvider;
        _storage = storage;
        _uow = uow;
        _options = options.Value;
        _logger = logger;
        _urlSigner = urlSigner;
        _sharedAccess = sharedAccess;
        _partQueue = partQueue;
    }

    public IReadOnlyList<VoiceDto> GetAvailableVoices() => SupportedVoices;

    public async Task<AudioResultDto> SynthesizeSectionAudioAsync(
        Guid userId, Guid documentId, Guid sectionId, string? voice, decimal? speed, CancellationToken ct = default)
    {
        var document = await _documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            throw new NotFoundException("Belge bulunamadı.");

        var section = await _sections.Query()
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.DocumentId == documentId, ct);

        if (section is null)
            throw new NotFoundException("Bölüm bulunamadı.");

        var safeVoice = string.IsNullOrWhiteSpace(voice) ? _options.DefaultVoice : voice.Trim();
        var safeSpeed = Math.Clamp(speed ?? _options.DefaultSpeed, 0.5m, 2.0m);

        return await GetOrCreateAudioAsync(
            documentId: documentId,
            sectionId: sectionId,
            summaryId: null,
            text: section.Content,
            title: section.Title,
            voice: safeVoice,
            speed: safeSpeed,
            ct: ct);
    }

    public async Task<AudioResultDto> SynthesizeSummaryAudioAsync(
        Guid userId, Guid summaryId, string? voice, decimal? speed, CancellationToken ct = default)
    {
        var summary = await _summaries.GetByIdAsync(summaryId, ct);
        if (summary is null || !await CanViewSummaryAsync(userId, summary, ct))
            throw new NotFoundException("Özet bulunamadı.");

        var safeVoice = string.IsNullOrWhiteSpace(voice) ? _options.DefaultVoice : voice.Trim();
        var safeSpeed = Math.Clamp(speed ?? _options.DefaultSpeed, 0.5m, 2.0m);

        return await GetOrCreateAudioAsync(
            documentId: summary.DocumentId,
            sectionId: null,
            summaryId: summaryId,
            text: summary.Content,
            title: "Özet",
            voice: safeVoice,
            speed: safeSpeed,
            ct: ct);
    }

    public async Task<SectionAudioPartsDto> GetSectionAudioPartsAsync(
        Guid userId, Guid documentId, Guid sectionId, string? voice, decimal? speed, CancellationToken ct = default)
    {
        var document = await _documents.GetByIdAsync(documentId, ct);
        if (document is null || document.OwnerId != userId)
            throw new NotFoundException("Belge bulunamadı.");

        var section = await _sections.Query()
            .FirstOrDefaultAsync(s => s.Id == sectionId && s.DocumentId == documentId, ct);
        if (section is null)
            throw new NotFoundException("Bölüm bulunamadı.");

        var safeVoice = string.IsNullOrWhiteSpace(voice) ? _options.DefaultVoice : voice.Trim();
        var safeSpeed = Math.Clamp(speed ?? _options.DefaultSpeed, 0.5m, 2.0m);
        var fullText = section.Content?.Trim() ?? string.Empty;

        // Bölümün tamamı daha önce seslendirildiyse tek parça olarak hemen hazırdır
        var whole = await _audioAssets.FindByHashAsync(ComputeSha256(fullText), safeVoice, safeSpeed, ct);
        if (whole is not null)
        {
            var part = new AudioPartDto(0, true, whole.Id, _urlSigner.CreateUrl(whole.Id), whole.DurationSeconds, fullText.Length);
            return new SectionAudioPartsDto(sectionId, safeVoice, safeSpeed, 1, 1, true, [part]);
        }

        var chunks = TextChunker.SplitIntoChunks(fullText).Select(c => c.Trim()).Where(c => c.Length > 0).ToList();
        if (chunks.Count == 0) chunks.Add("İçerik boş.");

        var parts = new List<AudioPartDto>(chunks.Count);
        for (int i = 0; i < chunks.Count; i++)
        {
            var chunk = chunks[i];
            var asset = await _audioAssets.FindByHashAsync(ComputeSha256(chunk), safeVoice, safeSpeed, ct);
            var key = PartKey(chunk, safeVoice, safeSpeed);

            // İlk parça istek içinde üretilir ki oynatıcı hemen başlayabilsin
            if (asset is null && i == 0 && (_partQueue is null || _partQueue.TryBegin(key)))
            {
                try
                {
                    var created = await GetOrCreateAudioAsync(documentId, sectionId, null, chunk, string.Empty, safeVoice, safeSpeed, ct);
                    parts.Add(new AudioPartDto(i, true, created.AudioId, created.Url, created.DurationSeconds, chunk.Length));
                    continue;
                }
                finally
                {
                    _partQueue?.Complete(key);
                }
            }

            if (asset is not null)
            {
                parts.Add(new AudioPartDto(i, true, asset.Id, _urlSigner.CreateUrl(asset.Id), asset.DurationSeconds, chunk.Length));
                continue;
            }

            // Kalan parçalar arka planda sırayla üretilir; istemci bu uç noktayı tekrar sorgular
            if (_partQueue is not null)
                await _partQueue.EnqueueAsync(new AudioPartJob(documentId, chunk, safeVoice, safeSpeed, key), ct);

            parts.Add(new AudioPartDto(i, false, null, null, null, chunk.Length));
        }

        var ready = parts.Count(p => p.IsReady);
        return new SectionAudioPartsDto(sectionId, safeVoice, safeSpeed, parts.Count, ready, ready == parts.Count, parts);
    }

    /// <summary>Ses parçasının kuyruk anahtarı: önbellek anahtarıyla aynı üçlü (metin özeti, ses, hız).</summary>
    public static string PartKey(string text, string voice, decimal speed) =>
        $"{ComputeSha256(text.Trim())}|{voice}|{speed.ToString(System.Globalization.CultureInfo.InvariantCulture)}";

    public async Task<AudioResultDto> SynthesizeTextAudioAsync(
        Guid documentId, string text, string? voice, decimal? speed, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new BusinessValidationException("Text", "Seslendirilecek metin boş olamaz.");

        var safeVoice = string.IsNullOrWhiteSpace(voice) ? _options.DefaultVoice : voice.Trim();
        var safeSpeed = Math.Clamp(speed ?? _options.DefaultSpeed, 0.5m, 2.0m);

        return await GetOrCreateAudioAsync(
            documentId: documentId,
            sectionId: null,
            summaryId: null,
            text: text,
            title: string.Empty,
            voice: safeVoice,
            speed: safeSpeed,
            ct: ct);
    }

    private async Task<bool> CanViewSummaryAsync(Guid userId, Summary summary, CancellationToken ct) =>
        summary.OwnerId == userId ||
        (_sharedAccess is not null &&
         await _sharedAccess.CanViewAsync(userId, SharedContentType.Summary, summary.Id, summary.OwnerId, ct));

    public async Task<(Stream Stream, string ContentType, long FileLength)> GetAudioStreamAsync(Guid audioId, CancellationToken ct = default)
    {
        var asset = await _audioAssets.GetByIdAsync(audioId, ct);
        if (asset is null)
            throw new NotFoundException("Ses kaydı bulunamadı.");

        var stream = await _storage.OpenReadAsync(asset.StorageKey, ct);
        return (stream, "audio/mpeg", stream.Length);
    }

    private async Task<AudioResultDto> GetOrCreateAudioAsync(
        Guid documentId,
        Guid? sectionId,
        Guid? summaryId,
        string text,
        string title,
        string voice,
        decimal speed,
        CancellationToken ct)
    {
        var normalizedText = text?.Trim() ?? string.Empty;
        var contentHash = ComputeSha256(normalizedText);

        // 1. Önbellek kontrolü (aynı metin, aynı ses, aynı hız)
        var cached = await _audioAssets.FindByHashAsync(contentHash, voice, speed, ct);
        if (cached is not null)
        {
            _logger.LogInformation("TTS önbellek isabeti (Cache Hit): {ContentHash}, Ses: {Voice}, Hız: {Speed}",
                contentHash, voice, speed);

            return new AudioResultDto(
                cached.Id,
                _urlSigner.CreateUrl(cached.Id),
                cached.Voice,
                cached.Speed,
                cached.DurationSeconds,
                FromCache: true);
        }

        // 2. Önbellekte yoksa: metni parçala ve seslendir
        _logger.LogInformation("TTS önbellek ıskası (Cache Miss). Ses sentezleniyor: {ContentHash}", contentHash);
        var chunks = TextChunker.SplitIntoChunks(normalizedText);
        if (chunks.Count == 0)
        {
            chunks.Add("İçerik boş.");
        }

        // Parçalar en fazla MaxParallelSynthesis eşzamanlı istekle üretilir; birleştirme orijinal sırayla yapılır
        var parts = new byte[chunks.Count][];
        using (var gate = new SemaphoreSlim(MaxParallelSynthesis))
        {
            var tasks = chunks.Select(async (chunk, index) =>
            {
                await gate.WaitAsync(ct);
                try
                {
                    var ssml = SsmlBuilder.BuildSsml(chunk, voice, speed, addBreakAfterTitle: false);
                    parts[index] = await _ttsProvider.SynthesizeAsync(ssml, voice, speed, ct);
                }
                finally
                {
                    gate.Release();
                }
            }).ToList();

            await Task.WhenAll(tasks);
        }

        using var memoryStream = new MemoryStream();
        foreach (var audioBytes in parts)
        {
            await memoryStream.WriteAsync(audioBytes, ct);
        }

        memoryStream.Position = 0;
        var storageKey = await _storage.SaveAsync(memoryStream, $"audio/{documentId:N}", ".mp3", ct);

        // Yaklaşık süre hesabı (Türkçe ortalama ~15 karakter/sn at 1.0x hız)
        int estimatedDuration = Math.Max(1, (int)Math.Round((normalizedText.Length / 15.0) / (double)speed));

        var asset = new AudioAsset
        {
            DocumentId = documentId,
            SectionId = sectionId,
            SummaryId = summaryId,
            Voice = voice,
            Speed = speed,
            ContentHash = contentHash,
            StorageKey = storageKey,
            DurationSeconds = estimatedDuration
        };

        await _audioAssets.AddAsync(asset, ct);
        await _uow.SaveChangesAsync(ct);

        return new AudioResultDto(
            asset.Id,
            _urlSigner.CreateUrl(asset.Id),
            asset.Voice,
            asset.Speed,
            asset.DurationSeconds,
            FromCache: false);
    }

    private static string ComputeSha256(string input)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
        return Convert.ToHexStringLower(bytes);
    }
}
