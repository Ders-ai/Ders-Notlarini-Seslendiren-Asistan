using System.Globalization;
using SesliAsistan.Business.Speech;

namespace SesliAsistan.YapayZeka.Hafta9.Kaynak;

/// <summary>
/// Üretilen bir ifadenin anlamlı kelime köklerinin bölüm metninde ne oranda geçtiğini hesaplar.
/// Bilgi kartı doğrulayıcısı ve Groq özet doğrulayıcısı aynı Türkçe kök karşılaştırmasını kullanır.
/// </summary>
public static class KaynakKokKarsilastirici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    /// <summary>Açıklama cümlesi kurmak için kullanılan, kendisi bilgi taşımayan kelimelerin kökleri (ilk 5 harf).</summary>
    public static readonly IReadOnlySet<string> AciklamaKokleri = new HashSet<string>(StringComparer.Ordinal)
    {
        "kulla", "sağla", "ifade", "eder", "edil", "edile", "edili", "etme", "etmek", "olara", "olan", "olma", "olmas",
        "olup", "oldu", "olduğ", "oluşu", "oluşa", "içeri", "içere", "göste", "belir", "tanım", "açıkl", "anlam",
        "kavra", "süreç", "sürec", "yönte", "amaçl", "amacı", "yardı", "yapıl", "yapma", "yönel", "ilişk", "sayes",
        "arası", "üzeri", "çeşit", "farkl", "biçim", "şekil", "şekli", "durum", "konu", "alan", "alır", "verir", "yer"
    };

    /// <summary>Metnin kökleri. Önce Türkçe küçük harfe çevrilir: "İşlem" ile "işlem" aynı kelime sayılsın.</summary>
    public static HashSet<string> Kokler(string metin) => TextRankSummarizer.TokenizeAndStem(metin.ToLower(Tr));

    /// <summary>Kısa kelimelerde ek kökü değiştirir ("veri" / "veril"); biri diğerinin başıysa aynı kök sayılır.</summary>
    public static bool MetindeVar(string kok, IReadOnlySet<string> metinKokleri) =>
        metinKokleri.Contains(kok) ||
        metinKokleri.Any(m => (m.Length >= 4 && kok.StartsWith(m, StringComparison.Ordinal)) ||
                              (kok.Length >= 4 && m.StartsWith(kok, StringComparison.Ordinal)));

    /// <summary>
    /// İfadenin anlamlı köklerinden bölüm metninde geçenlerin oranı. Metinde olmayan açıklama kelimeleri
    /// (<see cref="AciklamaKokleri"/> ve <paramref name="ekAciklamaKokleri"/>) hesaba katılmaz.
    /// Anlamlı kelime yoksa null döner.
    /// </summary>
    public static double? KaynakOrani(string ifade, IReadOnlySet<string> metinKokleri,
        IReadOnlySet<string>? ekAciklamaKokleri = null)
    {
        var kokler = Kokler(ifade)
            .Select(k => (Kok: k, Var: MetindeVar(k, metinKokleri)))
            .Where(x => x.Var || !(AciklamaKokleri.Contains(x.Kok) || (ekAciklamaKokleri?.Contains(x.Kok) ?? false)))
            .ToList();
        return kokler.Count == 0 ? null : (double)kokler.Count(x => x.Var) / kokler.Count;
    }
}
