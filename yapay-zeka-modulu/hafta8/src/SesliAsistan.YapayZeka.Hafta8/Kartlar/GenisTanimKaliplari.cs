using System.Text.RegularExpressions;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;

namespace SesliAsistan.YapayZeka.Hafta8.Kartlar;

/// <summary>Hafta 7 düzeltme analizinden gelen ek tanım kalıpları.</summary>
public static class GenisTanimKaliplari
{
    public static readonly string[] Ifadeler =
    [
        "ifade eder", "ifade edilir", "anlamına gelir", "olarak bilinir", "olarak tanımlanır",
        "olarak tanımlanmaktadır", "demektir", "denilmektedir", "şeklinde tanımlanır"
    ];

    internal static readonly Regex Kalip = new(
        @"\b(?:" + string.Join("|", Ifadeler.Select(i => Regex.Escape(i).Replace("\\ ", @"\s+"))) + @")\b",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
}

/// <summary>
/// Uygulamadaki DefinitionMatcher'ı genişletir. Onun bulduğu tanım güçlü bir kalıptan gelmiyorsa
/// (zayıf "-dır" eki ya da yalnızca terimin geçtiği cümle) yeni kalıplarla tekrar aranır.
/// </summary>
public class GenisTanimEslestirici : IDefinitionMatcher
{
    private readonly IDefinitionMatcher _ic;

    public GenisTanimEslestirici(IDefinitionMatcher ic) => _ic = ic;

    public string? FindDefinition(string term, string text) => Match(term, text)?.Definition;

    /// <summary>
    /// Uygulamanın eşleşmesi güçlü bir kalıptan gelmiyorsa yeni kalıplarla tekrar arar. Yeni kalıpla bulunan tanım
    /// da kalıp kaynaklı (FromPattern = true) sayılır; böylece kart "Düzenlemeniz önerilir" etiketi almaz.
    /// </summary>
    public DefinitionMatch? Match(string term, string text)
    {
        var eslesme = _ic.Match(term, text);
        if (string.IsNullOrWhiteSpace(term) || string.IsNullOrWhiteSpace(text)) return eslesme;
        // Güçlü kalıplar ("X: ...", "denir", "adlandırılır") her zaman öncelikli
        if (eslesme is not null && GucluKalip(term, eslesme.Definition, text)) return eslesme;

        var kok = KeyTermExtractor.GetF5Stem(term);
        foreach (var cumle in TextChunker.SplitIntoSentences(text))
        {
            if (!GenisTanimKaliplari.Kalip.IsMatch(cumle)) continue;
            if (!TerimIceriyor(cumle, term, kok)) continue;
            var c = cumle.Trim();
            return new DefinitionMatch(c.EndsWith('.') || c.EndsWith('!') || c.EndsWith('?') ? c : c + ".", true);
        }
        // Yeni kalıp yoksa uygulamanın sonucu (zayıf "-dır" kalıbı ya da terim cümlesi) aynen döner
        return eslesme;
    }

    private static readonly Regex GucluFiil = new(@"\b(?:denir|denilir|adlandırılır|denmektedir)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    /// <summary>
    /// "-dır/-dir" eki zayıf bir kalıptır: "Graf konusu önemlidir." gibi tanım olmayan cümleleri de yakalar.
    /// Bu yüzden yeni kalıplar yalnızca iki nokta, "denir" ve "adlandırılır" kalıplarının gerisinde kalır.
    /// </summary>
    private static bool GucluKalip(string terim, string tanim, string metin) =>
        GucluFiil.IsMatch(tanim) ||
        Regex.IsMatch(metin, $@"^\s*{Regex.Escape(terim.Trim())}\s*:\s*{Regex.Escape(tanim.Trim().TrimEnd('.'))}",
            RegexOptions.IgnoreCase | RegexOptions.Multiline);

    private static bool TerimIceriyor(string cumle, string terim, string kok)
    {
        if (cumle.Contains(terim, StringComparison.OrdinalIgnoreCase)) return true;
        return Regex.Split(cumle.ToLowerInvariant(), @"[^\p{L}0-9]+")
            .Any(w => w.Length > 0 && KeyTermExtractor.GetF5Stem(w).Equals(kok, StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>Yeni kalıpları da "güvenilir" sayan kart güven değerlendiricisi.</summary>
public class GenisKartGuvenDegerlendirici : IKartGuvenDegerlendirici
{
    private readonly IKartGuvenDegerlendirici _ic;

    public GenisKartGuvenDegerlendirici(IKartGuvenDegerlendirici? ic = null) => _ic = ic ?? new KartGuvenDegerlendirici();

    public KartGuvenSonucu Degerlendir(string terim, string? tanim, string bolumMetni)
    {
        var s = _ic.Degerlendir(terim, tanim, bolumMetni);
        if (s.Kaynak == TanimKaynagi.TerimCumlesi && tanim is not null && GenisTanimKaliplari.Kalip.IsMatch(tanim))
            return new KartGuvenSonucu(TanimKaynagi.Kalip, false, "Genişletilmiş tanım kalıbı (ifade eder / anlamına gelir / olarak bilinir ...).");
        return s;
    }
}
