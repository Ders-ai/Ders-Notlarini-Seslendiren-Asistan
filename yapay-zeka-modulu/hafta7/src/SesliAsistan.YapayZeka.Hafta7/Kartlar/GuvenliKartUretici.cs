using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Hafta7.Kartlar;

public record UretilenKart(string Front, string Back, bool NeedsReview, TanimKaynagi Kaynak, int OrderIndex);

public interface IGuvenliKartUretici
{
    IReadOnlyList<UretilenKart> Uret(string bolumBasligi, string bolumMetni);
}

/// <summary>
/// FlashcardService'teki kart üretimiyle aynı adımlar (anahtar terim → tanım eşleştirme → sabit yedek),
/// ek olarak her kart için NeedsReview kararı. Kerim FlashcardService içinde bu sınıfı çağırıp
/// Flashcard.NeedsReview alanını doldurabilir.
/// </summary>
public class GuvenliKartUretici : IGuvenliKartUretici
{
    private readonly IKeyTermExtractor _terimler;
    private readonly IDefinitionMatcher _tanimlar;
    private readonly IKartGuvenDegerlendirici _guven;

    public GuvenliKartUretici(IKeyTermExtractor terimler, IDefinitionMatcher tanimlar, IKartGuvenDegerlendirici guven)
    {
        _terimler = terimler;
        _tanimlar = tanimlar;
        _guven = guven;
    }

    public IReadOnlyList<UretilenKart> Uret(string bolumBasligi, string bolumMetni)
    {
        var metin = bolumMetni ?? string.Empty;
        var kartlar = new List<UretilenKart>();
        foreach (var t in _terimler.ExtractKeyTerms(metin, bolumBasligi))
        {
            var tanim = _tanimlar.FindDefinition(t.Term, metin);
            var g = _guven.Degerlendir(t.Term, tanim, metin);
            kartlar.Add(new UretilenKart(t.Term, tanim ?? $"{t.Term} kavramı bu bölümde açıklanmıştır.",
                g.NeedsReview, g.Kaynak, kartlar.Count));
        }

        if (kartlar.Count == 0 && !string.IsNullOrWhiteSpace(bolumBasligi))
        {
            var arka = metin.Length > 200 ? metin[..200] + "..." : metin;
            kartlar.Add(new UretilenKart(bolumBasligi, arka, true, TanimKaynagi.SabitYedek, 0));
        }
        return kartlar;
    }
}
