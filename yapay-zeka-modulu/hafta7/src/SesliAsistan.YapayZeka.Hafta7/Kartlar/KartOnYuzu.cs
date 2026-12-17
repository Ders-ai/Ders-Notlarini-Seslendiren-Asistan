using System.Globalization;
using System.Text.RegularExpressions;

namespace SesliAsistan.YapayZeka.Hafta7.Kartlar;

/// <summary>
/// Anahtar terimi kartın ön yüzüne uygun yazar: metindeki özgün yazım ("IIoT"), yalın hâl ("dijitalleşmenin" →
/// "Dijitalleşme") ve büyük baş harf. Anahtar terim çıkarıcı, kelimenin metindeki en uzun (ekli) biçimini seçer.
/// </summary>
public static class KartOnYuzu
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private const RegexOptions Secenek = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;

    // "araçlarının", "verilerini", "müşterilerin" → çoğul kök; tamlamada ("üretim araçlarının") iyelik eki kalır
    private static readonly Regex CogulEk = new(@"^(.{2,}l[ae]r)(?:[ıi](?:n[ıi]n|n[ıiae]|nd[ae]n?)?|[ıi]n)$", Secenek);
    private static readonly Regex CogulIyelikEk = new(@"^(.{2,}l[ae]r[ıi])(?:n[ıi]n|n[ıiae]|nd[ae]n?)$", Secenek);
    // "dijitalleşmenin" → "dijitalleşme", "sisteminin" → "sistemi"
    private static readonly Regex TamlayanEk = new(@"^(.{4,}[aeıioöuü])n[ıiuü]n$", Secenek);
    // "performansını" → "performansı", "yapısında" → "yapısı"
    private static readonly Regex IyelikSonrasiEk = new(@"^(.{4,}[ıiuü])n(?:[ıiuüae]|d[ae]n?)$", Secenek);
    // "dijitalleşmesini/sinin/si" → "dijitalleşme"; "dijitalleşmede", "dijitalleşmeyi"
    private static readonly Regex MastarEk = new(@"^(.{4,}m[ae])(?:s[ıi]|d[ae]n?|y[ıiae])$", Secenek);

    public static string Duzelt(string terim, string metin)
    {
        var kelimeler = OzgunYazim(terim.Trim(), metin).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (kelimeler.Length == 0) return terim;

        kelimeler[^1] = Yalin(kelimeler[^1], tamlama: kelimeler.Length > 1);
        var sonuc = string.Join(' ', kelimeler);
        return sonuc[..1].ToUpper(Tr) + sonuc[1..];
    }

    internal static string Yalin(string kelime, bool tamlama)
    {
        if (tamlama && CogulIyelikEk.Match(kelime) is { Success: true } i) return i.Groups[1].Value;
        if (tamlama && kelime.EndsWith("ları", StringComparison.OrdinalIgnoreCase)) return kelime;
        if (tamlama && kelime.EndsWith("leri", StringComparison.OrdinalIgnoreCase)) return kelime;
        if (CogulEk.Match(kelime) is { Success: true } c) return c.Groups[1].Value;

        var k = kelime;
        if (TamlayanEk.Match(k) is { Success: true } t) k = t.Groups[1].Value;
        else if (IyelikSonrasiEk.Match(k) is { Success: true } y) k = y.Groups[1].Value;
        if (MastarEk.Match(k) is { Success: true } m) k = m.Groups[1].Value;
        return k;
    }

    private static string OzgunYazim(string terim, string metin)
    {
        var desen = string.Join(@"\s+", terim.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Regex.Escape));
        var m = Regex.Match(metin, $@"(?<!\p{{L}}){desen}(?!\p{{L}})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        return m.Success ? Regex.Replace(m.Value, @"\s+", " ") : terim;
    }
}
