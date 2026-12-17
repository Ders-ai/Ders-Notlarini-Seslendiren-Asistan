using System.Text.RegularExpressions;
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
        var onYuzler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var arkaYuzler = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        IReadOnlyList<string>? cumleler = null;

        // Aynı tanıma düşen terimler atlandığı için fazladan aday istenir
        foreach (var t in _terimler.ExtractKeyTerms(metin, bolumBasligi, maxTerms: EnFazlaKart * 3))
        {
            if (kartlar.Count == EnFazlaKart) break;
            if (t.Term.Count(char.IsLetter) < 3) continue; // "50x", "1970" gibi adaylar kavram değildir

            var tanim = _tanimlar.FindDefinition(t.Term, metin);
            if (tanim is null) continue;
            if (arkaYuzler.Contains(Anahtar(tanim)))
            {
                // Bu cümle başka bir kartın arkasında: terimin geçtiği, henüz kullanılmamış bir cümle ara
                cumleler ??= TextChunker.SplitIntoSentences(metin);
                tanim = cumleler.Where(c => Iceriyor(c, t.Term) && !arkaYuzler.Contains(Anahtar(c)))
                    .OrderByDescending(c => c.Length).FirstOrDefault();
                if (tanim is null) continue;
            }

            var on = KartOnYuzu.Duzelt(t.Term, metin);
            if (!onYuzler.Add(on)) continue;
            arkaYuzler.Add(Anahtar(tanim));

            var g = _guven.Degerlendir(t.Term, tanim, metin);
            kartlar.Add(new UretilenKart(on, Kisalt(Duzle(tanim)), g.NeedsReview, g.Kaynak, kartlar.Count));
        }

        if (kartlar.Count == 0 && !string.IsNullOrWhiteSpace(bolumBasligi))
        {
            var arka = metin.Length > 200 ? metin[..200] + "..." : metin;
            kartlar.Add(new UretilenKart(bolumBasligi, arka, true, TanimKaynagi.SabitYedek, 0));
        }
        return kartlar;
    }

    /// <summary>Bir bölümden en fazla bu kadar kural tabanlı kart üretilir.</summary>
    private const int EnFazlaKart = 15;

    /// <summary>Kartın arkasına sığacak uzunluk.</summary>
    private const int EnFazlaArka = 300;

    /// <summary>PDF satır sonlarını ve fazla boşlukları temizler.</summary>
    private static string Duzle(string s) => Regex.Replace(s, @"\s+", " ").Trim();

    /// <summary>Karşılaştırma biçimi: tanım eşleştirici cümle sonuna nokta ekleyebilir.</summary>
    private static string Anahtar(string s) => Duzle(s).TrimEnd('.', '!', '?', ' ');

    private static string Kisalt(string s)
    {
        if (s.Length <= EnFazlaArka) return s;
        var bosluk = s.LastIndexOf(' ', EnFazlaArka - 1);
        return s[..(bosluk > 0 ? bosluk : EnFazlaArka)].TrimEnd(',', ';', ':', ' ') + "…";
    }

    private static bool Iceriyor(string cumle, string terim)
    {
        var kokler = Regex.Split(cumle.ToLowerInvariant(), @"[^\p{L}0-9]+").Select(KeyTermExtractor.GetF5Stem).ToHashSet();
        return terim.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(k => kokler.Contains(KeyTermExtractor.GetF5Stem(k)));
    }
}
