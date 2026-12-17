using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka;
using SesliAsistan.YapayZeka.Hafta7;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta8;
using SesliAsistan.YapayZeka.Hafta8.Ozet;
using SesliAsistan.YapayZeka.Hafta9;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;
using SesliAsistan.YapayZeka.Hafta9.Ozet;

namespace SesliAsistan.API.YapayZeka;

/// <summary>
/// Yapay zekâ modüllerini (yapay-zeka-modulu/hafta6..hafta9) uygulamaya bağlar.
/// Modüller Business katmanına başvurduğu için kayıt API katmanında yapılır; Business'taki
/// IFlashcardContentGenerator, ITitleAwareSummarizer ve IGenerativeSummarizer arayüzleri buradaki adaptörlerle modüllere bağlanır.
/// </summary>
public static class YapayZekaModulKaydi
{
    /// <summary>AddBusiness çağrısından SONRA çağrılmalıdır; modüller Business'taki bazı kayıtları değiştirir.</summary>
    public static IServiceCollection AddYapayZekaModulleri(this IServiceCollection services, IConfiguration configuration)
    {
        // Modüllerin belirttiği sıra: Hafta 6 → 7 → 8 → 9
        services.AddYapayZekaYedekleri(configuration);   // TTS: Azure → Piper, test soruları: Groq → Ollama → Mock
        services.AddYapayZekaHafta7(configuration);      // kota takibi, güvenli kural tabanlı kartlar
        services.AddYapayZekaHafta8(configuration);      // terim filtresi, geniş tanım kalıpları, cümle zamanlaması
        services.AddYapayZekaHafta9(configuration);      // kaynak kısıtlı GenAI kartları, paragraf ağırlıklı özet

        services.AddScoped<IFlashcardContentGenerator, KaynakliKartUreticiAdaptoru>();
        services.AddSingleton<ITitleAwareSummarizer, BaslikliOzetleyiciAdaptoru>();
        services.AddScoped<IGenerativeSummarizer, GroqOzetleyiciAdaptoru>();
        services.AddSingleton<IFlashcardCorrectionSink, KartDuzeltmeDeposuAdaptoru>();
        return services;
    }
}

/// <summary>FlashcardService'in kart üreticisini Hafta 9'un kaynak kısıtlı kart üretim servisine bağlar.</summary>
public sealed class KaynakliKartUreticiAdaptoru : IFlashcardContentGenerator
{
    private readonly IKaynakliKartUretimServisi _servis;

    public KaynakliKartUreticiAdaptoru(IKaynakliKartUretimServisi servis) => _servis = servis;

    public async Task<IReadOnlyList<GeneratedFlashcard>> GenerateAsync(
        Guid documentId, Guid sectionId, int count, CancellationToken ct = default)
    {
        var adet = Math.Clamp(count, 1, KaynakliKartUretimServisi.EnFazlaKart);
        var sonuc = await _servis.UretAsync(documentId, sectionId, adet, ct);
        return sonuc.Kartlar.Select(k => new GeneratedFlashcard(k.Front, k.Back, k.NeedsReview)).ToList();
    }
}

/// <summary>SummaryService'e bölüm başlığını da kullanan (paragraf ağırlıklı) özetleyiciyi bağlar.</summary>
public sealed class BaslikliOzetleyiciAdaptoru : ITitleAwareSummarizer
{
    private readonly IBaslikliOzetleyici _ozetleyici;

    public BaslikliOzetleyiciAdaptoru(IBaslikliOzetleyici ozetleyici) => _ozetleyici = ozetleyici;

    public string Summarize(string text, string? title, SesliAsistan.Entities.Enums.SummaryLength length) =>
        _ozetleyici.Ozetle(text, title, length);
}

/// <summary>
/// SummaryService'e kaynak alıntılı Groq özetini bağlar. Groq kullanılamazsa ya da cümlelerin çoğu uydurma
/// kontrolünden geçemezse null döner; SummaryService de TextRank (paragraf ağırlıklı) özetini kullanır.
/// </summary>
public sealed class GroqOzetleyiciAdaptoru : IGenerativeSummarizer
{
    private readonly IGroqOzetServisi _servis;

    public GroqOzetleyiciAdaptoru(IGroqOzetServisi servis) => _servis = servis;

    public async Task<GeneratedSummary?> TrySummarizeAsync(string text, string? title,
        SesliAsistan.Entities.Enums.SummaryLength length, CancellationToken ct = default)
    {
        var sonuc = await _servis.OzetleAsync(text, title, length, ct);
        return sonuc.Kaynak == OzetKaynagiTuru.Groq && !string.IsNullOrWhiteSpace(sonuc.Metin)
            ? new GeneratedSummary(sonuc.Metin, "Groq")
            : null;
    }
}

/// <summary>
/// Hafta 7: Kullanıcının düzelttiği kart tanımlarını yapay zekâ modülünün düzeltme deposuna (JSONL) yazar.
/// Değerlendirme aracının <c>kalip-adaylari</c> komutu bu dosyadan yeni tanım kalıbı adayları çıkarır.
/// Depo kişisel veri tutmaz: yalnızca terim, eski ve yeni tanım.
/// </summary>
public sealed class KartDuzeltmeDeposuAdaptoru : IFlashcardCorrectionSink
{
    private readonly IKartDuzeltmeDeposu _depo;
    private readonly TimeProvider _saat;

    public KartDuzeltmeDeposuAdaptoru(IKartDuzeltmeDeposu depo, TimeProvider saat)
    {
        _depo = depo;
        _saat = saat;
    }

    public Task RecordAsync(string term, string oldDefinition, string newDefinition, bool wasFlagged, CancellationToken ct = default) =>
        _depo.KaydetAsync(new KartDuzeltmesi(
            term,
            oldDefinition,
            newDefinition,
            // Etiketli (düşük güvenli) kartın tanımı kalıptan değil, terimin geçtiği cümleden gelmişti
            wasFlagged ? TanimKaynagi.TerimCumlesi : TanimKaynagi.Kalip,
            _saat.GetUtcNow()), ct);
}
