using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta9.Kartlar;

public enum KartUretimKaynagi
{
    /// <summary>Kartlar GenAI ile üretildi ve kaynak kısıtlama doğrulamasından geçti.</summary>
    GenAI,
    /// <summary>GenAI kullanılamadı ya da hiç geçerli kart üretemedi; Hafta 7–8'in kural tabanlı kartları kullanıldı.</summary>
    KuralTabanli
}

/// <param name="Alinti">Arka yüzün dayandığı, bölüm metninden birebir alınmış cümle. Kural tabanlı kartlarda boş.</param>
public record KaynakliKart(string Front, string Back, string? Alinti, bool NeedsReview, int OrderIndex);

public record ElenenKart(HamKart Kart, KartRetNedeni Neden, string Aciklama);

public record KartUretimSonucu(
    IReadOnlyList<KaynakliKart> Kartlar,
    KartUretimKaynagi Kaynak,
    IReadOnlyList<ElenenKart> Elenenler);

public record BolumIcerigi(Guid Id, string Baslik, string Metin);

/// <summary>Bölümü okur. Uygulamada EF ile, testlerde bellekten.</summary>
public interface IBolumOkuyucu
{
    Task<BolumIcerigi?> OkuAsync(Guid belgeId, Guid bolumId, CancellationToken ct = default);
}

public class EfBolumOkuyucu : IBolumOkuyucu
{
    private readonly IGenericRepository<DocumentSection> _bolumler;
    public EfBolumOkuyucu(IGenericRepository<DocumentSection> bolumler) => _bolumler = bolumler;

    public async Task<BolumIcerigi?> OkuAsync(Guid belgeId, Guid bolumId, CancellationToken ct = default)
    {
        var b = await _bolumler.Query().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == bolumId && s.DocumentId == belgeId, ct);
        return b is null ? null : new BolumIcerigi(b.Id, b.Title, b.Content ?? "");
    }
}

public interface IKaynakliKartUretimServisi
{
    Task<KartUretimSonucu> UretAsync(Guid belgeId, Guid bolumId, int adet = 10, CancellationToken ct = default);
}

/// <summary>
/// Raporlardaki adıyla FlashcardGenerationService. Bölüm metnini kaynak kısıtlı istemle GenAI'ye gönderir,
/// her kartı <see cref="KartDogrulayici"/> ile kontrol eder ve arka yüze kaynak alıntısını ekler.
/// GenAI kullanılamazsa ya da hiçbir kart doğrulamadan geçemezse Hafta 7'nin kural tabanlı üreticisine döner.
/// Belgenin kullanıcıya ait olup olmadığı FlashcardService'te zaten kontrol edildiği için burada tekrar edilmez.
/// </summary>
public class KaynakliKartUretimServisi : IKaynakliKartUretimServisi
{
    public const int EnFazlaKart = 20;

    private readonly IBolumOkuyucu _bolumler;
    private readonly IKartModeli _model;
    private readonly KartDogrulayici _dogrulayici;
    private readonly IGuvenliKartUretici _kuralTabanli;
    private readonly ILogger<KaynakliKartUretimServisi> _logger;

    public KaynakliKartUretimServisi(IBolumOkuyucu bolumler, IKartModeli model, KartDogrulayici dogrulayici,
        IGuvenliKartUretici kuralTabanli, ILogger<KaynakliKartUretimServisi> logger)
    {
        _bolumler = bolumler;
        _model = model;
        _dogrulayici = dogrulayici;
        _kuralTabanli = kuralTabanli;
        _logger = logger;
    }

    public async Task<KartUretimSonucu> UretAsync(Guid belgeId, Guid bolumId, int adet = 10, CancellationToken ct = default)
    {
        if (belgeId == Guid.Empty || bolumId == Guid.Empty)
            throw new BusinessValidationException("sectionId", "Geçerli bir belge ve bölüm kimliği gönderilmelidir.");
        if (adet < 1 || adet > EnFazlaKart)
            throw new BusinessValidationException("count", $"Kart sayısı 1 ile {EnFazlaKart} arasında olmalıdır.");

        var bolum = await _bolumler.OkuAsync(belgeId, bolumId, ct)
                    ?? throw new NotFoundException("Bölüm bulunamadı.");
        if (string.IsNullOrWhiteSpace(bolum.Metin))
            throw new BusinessValidationException("sectionId", "Bölümde kart üretilecek metin yok.");

        var elenenler = new List<ElenenKart>();
        try
        {
            var cevap = await _model.TamamlaAsync(KartIstemi.SistemIstemi,
                KartIstemi.KullaniciIstemi(bolum.Baslik, GroqIstek.Kisalt(bolum.Metin), adet), ct);

            var kartlar = new List<KaynakliKart>();
            var gorulen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var gorulenArka = new HashSet<string>(StringComparer.Ordinal);
            foreach (var ham in KartIstemi.Cozumle(cevap))
            {
                var d = _dogrulayici.Dogrula(ham, bolum.Metin);
                if (!d.Gecerli) { elenenler.Add(new ElenenKart(ham, d.Neden, d.Aciklama)); continue; }
                var on = ham.Front!.Trim();
                if (!gorulen.Add(on)) continue; // aynı ön yüz iki kez gelmesin
                var alinti = TekSatir(ham.Quote!);
                var arka = d.AlintiyiKullan ? alinti : TekSatir(ham.Back!);
                if (!gorulenArka.Add(KartDogrulayici.Normalize(arka))) continue; // iki kartın arkası aynı olmasın
                kartlar.Add(d.AlintiyiKullan
                    ? new KaynakliKart(on, arka, alinti, true, kartlar.Count)
                    : new KaynakliKart(on, $"{arka}\n\nKaynak: “{alinti}”", alinti, false, kartlar.Count));
                if (kartlar.Count == adet) break;
            }

            if (elenenler.Count > 0)
                _logger.LogInformation("{Model}: {Elenen} kart kaynak kısıtlama doğrulamasından geçemedi ({Nedenler}).",
                    _model.Ad, elenenler.Count, string.Join(", ", elenenler.Select(e => $"{e.Neden}: {e.Aciklama}").Distinct().Take(5)));

            if (kartlar.Count > 0)
                return new KartUretimSonucu(kartlar, KartUretimKaynagi.GenAI, elenenler);

            _logger.LogWarning("{Model} geçerli kart üretemedi, kural tabanlı kartlara dönülüyor.", _model.Ad);
        }
        catch (SaglayiciKullanilamazException ex)
        {
            _logger.LogWarning("{Hata} Kural tabanlı kartlara dönülüyor.", ex.Message);
        }

        var yedek = _kuralTabanli.Uret(bolum.Baslik, bolum.Metin)
            .Take(adet)
            .Select((k, i) => new KaynakliKart(k.Front, k.Back, null, k.NeedsReview, i))
            .ToList();
        return new KartUretimSonucu(yedek, KartUretimKaynagi.KuralTabanli, elenenler);
    }

    /// <summary>PDF satır sonlarını temizler; kartta metin satır satır bölünmesin.</summary>
    private static string TekSatir(string s) =>
        string.Join(' ', s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
