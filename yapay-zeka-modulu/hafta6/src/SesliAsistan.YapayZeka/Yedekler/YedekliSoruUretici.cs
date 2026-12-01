using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>Zincirdeki bir sağlayıcı: eksik sorular için "şunlardan farklı üret" isteği gönderebilir.</summary>
public interface IHaricTutabilenSoruUretici
{
    string Ad { get; }
    Task<IReadOnlyList<QuizQuestionGeneratedDto>> UretAsync(string metin, int adet,
        IReadOnlyCollection<string>? haricTut, CancellationToken ct);
}

/// <summary>
/// Groq → Ollama → Mock zinciri.
/// - Sağlayıcı hata/kota verirse bir sonrakine geçer.
/// - Geçerli soru sayısı istenenden azsa aynı sağlayıcıdan eksikler en fazla N kez yeniden istenir.
/// - Hiçbir gerçek sağlayıcı soru üretemezse sahte (mock) üreticiye düşer; kısmi sonuçlar sahte sorularla karıştırılmaz.
/// </summary>
public class YedekliSoruUretici : IQuizGenerator
{
    private readonly IReadOnlyList<IHaricTutabilenSoruUretici> _zincir;
    private readonly IQuizGenerator _sonCare;
    private readonly int _yenidenDeneme;
    private readonly ILogger _logger;

    public YedekliSoruUretici(KatiGroqSoruUretici groq, OllamaSoruUretici ollama,
        IOptions<YedekDavranisOptions> davranis, ILogger<YedekliSoruUretici> logger)
        : this(new IHaricTutabilenSoruUretici[]
            {
                new Sarmal("Groq", groq.UretAsync),
                new Sarmal("Ollama", ollama.UretAsync)
            },
            new MockQuizGenerator(), davranis.Value.EksikSoruYenidenDeneme, logger)
    { }

    internal YedekliSoruUretici(IReadOnlyList<IHaricTutabilenSoruUretici> zincir, IQuizGenerator sonCare,
        int yenidenDeneme, ILogger logger)
    {
        _zincir = zincir;
        _sonCare = sonCare;
        _yenidenDeneme = Math.Max(0, yenidenDeneme);
        _logger = logger;
    }

    /// <summary>Son çağrıda soruları hangi sağlayıcının ürettiği (ölçüm aracı ve loglar için).</summary>
    public string? SonKullanilanSaglayici { get; private set; }

    public async Task<IReadOnlyList<QuizQuestionGeneratedDto>> GenerateAsync(string sectionText, int count, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sectionText) || count <= 0)
            return Array.Empty<QuizQuestionGeneratedDto>();

        foreach (var saglayici in _zincir)
        {
            var toplanan = new List<QuizQuestionGeneratedDto>();
            try
            {
                for (int deneme = 0; deneme <= _yenidenDeneme && toplanan.Count < count; deneme++)
                {
                    var eksik = count - toplanan.Count;
                    var haric = toplanan.Select(q => q.QuestionText).ToList();
                    var yeni = await saglayici.UretAsync(sectionText, eksik, haric.Count > 0 ? haric : null, ct);
                    foreach (var q in yeni)
                    {
                        if (toplanan.Count >= count) break;
                        if (toplanan.Any(t => string.Equals(t.QuestionText.Trim(), q.QuestionText.Trim(), StringComparison.OrdinalIgnoreCase)))
                            continue;
                        toplanan.Add(q);
                    }
                    if (yeni.Count == 0) break; // aynı sağlayıcıdan tekrar istemek işe yaramıyor
                }
            }
            catch (SaglayiciKullanilamazException ex)
            {
                _logger.LogWarning("{Saglayici} kullanılamadı ({Mesaj}); sıradaki sağlayıcıya geçiliyor.", saglayici.Ad, ex.Message);
                if (toplanan.Count == 0) continue;
            }

            if (toplanan.Count > 0)
            {
                if (toplanan.Count < count)
                    _logger.LogWarning("{Saglayici} yalnızca {Adet}/{Istenen} geçerli soru üretebildi.", saglayici.Ad, toplanan.Count, count);
                SonKullanilanSaglayici = saglayici.Ad;
                return toplanan;
            }
        }

        _logger.LogWarning("Hiçbir yapay zekâ sağlayıcısı soru üretemedi; sahte üreticiye düşülüyor.");
        SonKullanilanSaglayici = "Mock";
        return await _sonCare.GenerateAsync(sectionText, count, ct);
    }

    internal sealed class Sarmal : IHaricTutabilenSoruUretici
    {
        private readonly Func<string, int, IReadOnlyCollection<string>?, CancellationToken, Task<IReadOnlyList<QuizQuestionGeneratedDto>>> _f;
        public Sarmal(string ad, Func<string, int, IReadOnlyCollection<string>?, CancellationToken, Task<IReadOnlyList<QuizQuestionGeneratedDto>>> f)
        { Ad = ad; _f = f; }
        public string Ad { get; }
        public Task<IReadOnlyList<QuizQuestionGeneratedDto>> UretAsync(string metin, int adet, IReadOnlyCollection<string>? haricTut, CancellationToken ct)
            => _f(metin, adet, haricTut, ct);
    }
}
