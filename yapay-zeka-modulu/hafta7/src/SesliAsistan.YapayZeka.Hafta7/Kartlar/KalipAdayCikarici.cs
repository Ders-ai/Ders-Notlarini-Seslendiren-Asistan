using System.Globalization;
using System.Text.RegularExpressions;

namespace SesliAsistan.YapayZeka.Hafta7.Kartlar;

public record KalipAdayi(string Ifade, int Sayi, IReadOnlyList<string> OrnekTerimler);

/// <summary>
/// Kullanıcı düzeltmelerinden yeni tanım kalıbı adayları çıkarır.
/// Kullanıcının yazdığı tanımların sonundaki fiil öbeğine bakar ("... ifade eder", "... olarak bilinir",
/// "... anlamına gelir"). Birden fazla düzeltmede tekrar eden ve DefinitionMatcher'ın henüz tanımadığı
/// öbekler aday olarak raporlanır; kalıba eklenip eklenmeyeceğine ekip karar verir.
/// </summary>
public static class KalipAdayCikarici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Regex Kelime = new(@"\p{L}+", RegexOptions.Compiled);
    private static readonly Regex MevcutKalip = new(
        @"^(denir|denilir|adlandırılır|denmektedir)$|(?:dır|dir|dur|dür|tır|tir|tur|tür)$", RegexOptions.Compiled);

    public static IReadOnlyList<KalipAdayi> Cikar(IEnumerable<KartDuzeltmesi> duzeltmeler, int enAzTekrar = 2)
    {
        var sayac = new Dictionary<string, List<string>>();
        foreach (var d in duzeltmeler)
        {
            var ifade = SonOgek(d.YeniTanim);
            if (ifade is null) continue;
            if (!sayac.TryGetValue(ifade, out var terimler)) sayac[ifade] = terimler = new();
            if (!terimler.Contains(d.Terim, StringComparer.OrdinalIgnoreCase)) terimler.Add(d.Terim);
        }

        return sayac
            .Where(kv => kv.Value.Count >= enAzTekrar)
            .OrderByDescending(kv => kv.Value.Count).ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => new KalipAdayi(kv.Key, kv.Value.Count, kv.Value.Take(5).ToList()))
            .ToList();
    }

    /// <summary>Tanımın son iki kelimesi (ör. "ifade eder"); son kelime zaten bilinen bir kalıpsa null.</summary>
    internal static string? SonOgek(string? tanim)
    {
        if (string.IsNullOrWhiteSpace(tanim)) return null;
        var kelimeler = Kelime.Matches(tanim.ToLower(Tr)).Select(m => m.Value).ToList();
        if (kelimeler.Count < 3) return null;
        var son = kelimeler[^1];
        if (MevcutKalip.IsMatch(son)) return null;
        return kelimeler[^2] + " " + son;
    }
}
