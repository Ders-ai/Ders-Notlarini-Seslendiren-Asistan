using System.Globalization;
using System.Text.RegularExpressions;
using SesliAsistan.YapayZeka.Hafta9.Kaynak;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;

namespace SesliAsistan.YapayZeka.Hafta9.Ozet;

public enum OzetRetNedeni
{
    Yok,
    CumleBos,
    AlintiYok,
    /// <summary>Alıntı bölüm metnindeki hiçbir yere yeterince bağlı değil.</summary>
    AlintiMetindeYok,
    /// <summary>Cümledeki sayı, yüzde ya da tarih kendi alıntısında geçmiyor.</summary>
    SayiAlintidaYok,
    /// <summary>Cümledeki özel isim ya da kısaltma bölüm metninde geçmiyor.</summary>
    OzelIsimMetindeYok,
    /// <summary>Alıntıda olumsuzluk varken cümlede yok ya da tersi.</summary>
    OlumsuzlukFarki,
    /// <summary>Cümlenin anlamlı kelimelerinin çoğu bölüm metninde yok.</summary>
    DisBilgi
}

public record OzetDogrulamaSonucu(bool Gecerli, OzetRetNedeni Neden, string Aciklama)
{
    public static readonly OzetDogrulamaSonucu Tamam = new(true, OzetRetNedeni.Yok, "");
}

/// <summary>Bir bölüm metninin doğrulamada tekrar tekrar kullanılan hâlleri (her cümlede yeniden hesaplanmaz).</summary>
public sealed class OzetKaynagi
{
    public string Metin { get; }
    internal string Normal { get; }
    internal HashSet<string> Kokler { get; }
    internal HashSet<string> Sayilar { get; }
    internal IReadOnlyList<HashSet<string>> CumleKokleri { get; }

    public OzetKaynagi(string metin)
    {
        Metin = metin ?? "";
        Normal = KartDogrulayici.Normalize(Metin);
        Kokler = KaynakKokKarsilastirici.Kokler(Metin);
        Sayilar = OzetDogrulayici.SayilariBul(Metin);
        var cumleler = ParagrafAgirlikliOzetleyici.Cumlele(Metin).Select(c => c.Metin).ToList();
        // Alıntı iki cümleye yayılabilir: tek cümlelerin yanında ardışık ikililer de denenir
        var pencereler = new List<string>(cumleler);
        for (int i = 0; i + 1 < cumleler.Count; i++) pencereler.Add(cumleler[i] + " " + cumleler[i + 1]);
        CumleKokleri = pencereler.Select(KaynakKokKarsilastirici.Kokler).ToList();
    }
}

/// <summary>
/// Groq özetindeki her cümleyi kod tarafında denetler. İstem modele kuralları söyler; bu sınıf uydurma bilgiyi
/// kuralların uygulanıp uygulanmadığına bakmadan engeller. Geçemeyen cümle özetten çıkarılır.
/// </summary>
public class OzetDogrulayici
{
    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly Regex Sayi = new(@"\d+(?:[.,]\d+)*", RegexOptions.Compiled);
    private static readonly Regex Kelime = new(@"[\p{L}\p{N}]+(?:['’][\p{L}]+)?", RegexOptions.Compiled);

    /// <summary>Cümledeki anlamlı kelime köklerinin en az bu oranı bölüm metninde geçmelidir (kartlardaki eşik).</summary>
    public double EnAzKaynakOrani { get; init; } = 0.7;

    /// <summary>Metinde birebir geçmeyen alıntının, metindeki bir cümleyle (ya da ardışık iki cümleyle) en az bu oranda örtüşmesi gerekir.</summary>
    public double EnAzAlintiOrani { get; init; } = 0.8;

    /// <summary>Özet cümlesi kurarken kullanılan, kendisi bilgi taşımayan ek kökler ("bu bölümde ... anlatılıyor").</summary>
    private static readonly HashSet<string> OzetAciklamaKokleri = new(StringComparer.Ordinal)
    {
        "bölüm", "anlat", "özetl", "özet", "bahse", "bahsi", "değin", "ele", "alını", "alınd", "metin", "metni",
        "önemi", "öneml", "temel", "ayrıc", "ayrı", "örnek", "örneğ", "vurgu", "belirt", "söyle", "göre"
    };

    /// <summary>Yazıyla yazılmış sayılar ve ay adları: tarih/sayı sayılır, alıntıda da geçmelidir.
    /// Başka anlamı da olan "bir", "on", "yüz", "altı", "ekim", "kasım", "aralık" listede yok
    /// (tarihlerde gün ve yıl rakamla yazıldığı için yine denetlenir).</summary>
    private static readonly HashSet<string> SayiKelimeleri = new(StringComparer.Ordinal)
    {
        "iki", "üç", "dört", "beş", "yedi", "sekiz", "dokuz", "yirmi", "otuz", "kırk", "elli", "altmış", "yetmiş",
        "seksen", "doksan", "bin", "milyon", "milyar", "yarım", "çeyrek",
        "ocak", "şubat", "mart", "nisan", "mayıs", "haziran", "temmuz", "ağustos", "eylül"
    };

    private static readonly HashSet<string> OlumsuzKelimeler = new(StringComparer.Ordinal)
    {
        "değil", "değildir", "değildi", "değiller", "değildirler", "yok", "yoktur", "yoktu", "hiç", "hiçbir", "hiçbiri",
        "asla", "hayır"
    };

    /// <summary>Türkçe olumsuz fiil ekleri: -maz/-mez, -mıyor, -madı, -mamış, -mayan, -mayacak, -mamalı, -mamak.</summary>
    private static readonly Regex OlumsuzEk = new(
        @"^\p{L}{2,}?(?:m[ae]z|m[ıiuü]yor|m[ae]d[ıiuü]|m[ae]m[ıiuü]ş|m[ae]y[ae]n|m[ae]y[ae]c[ae]k|m[ae]m[ae]l[ıi]|m[ae]m[ae]k)",
        RegexOptions.Compiled);

    public OzetDogrulamaSonucu Dogrula(HamOzetCumlesi c, OzetKaynagi kaynak)
    {
        var cumle = c.Text?.Trim() ?? "";
        var alinti = c.Quote?.Trim() ?? "";
        if (cumle.Length == 0) return Ret(OzetRetNedeni.CumleBos, "Cümle boş.");
        if (alinti.Length == 0) return Ret(OzetRetNedeni.AlintiYok, "Kaynak alıntısı yok.");

        // 1) Alıntı metne bağlı olmalı: birebir (boşluk, satır sonu, büyük/küçük harf farkı sayılmaz)
        //    ya da metindeki tek bir cümleyle (veya ardışık iki cümleyle) güçlü kök örtüşmesi, sayıları da metinde.
        if (!kaynak.Normal.Contains(KartDogrulayici.Normalize(alinti), StringComparison.Ordinal))
        {
            var yabanci = SayilariBul(alinti).FirstOrDefault(s => !kaynak.Sayilar.Contains(s));
            if (yabanci is not null)
                return Ret(OzetRetNedeni.AlintiMetindeYok, $"Alıntıdaki '{yabanci}' bölüm metninde geçmiyor.");
            double enIyi = kaynak.CumleKokleri
                .Select(k => KaynakKokKarsilastirici.KaynakOrani(alinti, k) ?? 0)
                .DefaultIfEmpty(0).Max();
            if (enIyi < EnAzAlintiOrani)
                return Ret(OzetRetNedeni.AlintiMetindeYok,
                    $"Alıntı bölüm metninde geçmiyor (en yakın cümleyle örtüşme %{enIyi * 100:0}).");
        }

        // 2) Cümledeki her sayı, yüzde ve tarih kendi alıntısında geçmeli
        var alintiSayilari = SayilariBul(alinti);
        var eksikSayi = SayilariBul(cumle).FirstOrDefault(s => !alintiSayilari.Contains(s));
        if (eksikSayi is not null)
            return Ret(OzetRetNedeni.SayiAlintidaYok, $"Cümledeki '{eksikSayi}' alıntıda geçmiyor.");

        // 3) Cümledeki özel isim ve kısaltmalar bölüm metninde geçmeli
        var isim = OzelIsimler(cumle).FirstOrDefault(i => !MetindeKelimeVar(i, kaynak.Normal));
        if (isim is not null)
            return Ret(OzetRetNedeni.OzelIsimMetindeYok, $"Cümledeki '{isim}' bölüm metninde geçmiyor.");

        // 4) Olumsuzluk: alıntıda var cümlede yok ya da tersi
        bool cumleOlumsuz = OlumsuzMu(cumle), alintiOlumsuz = OlumsuzMu(alinti);
        if (cumleOlumsuz != alintiOlumsuz)
            return Ret(OzetRetNedeni.OlumsuzlukFarki,
                cumleOlumsuz ? "Cümle olumsuz, alıntı olumlu." : "Alıntı olumsuz, cümle olumlu.");

        // 5) Anlamlı kelimelerin yeterli oranı bölüm metninde bulunmalı (kart doğrulayıcısıyla ortak karşılaştırma)
        var oran = KaynakKokKarsilastirici.KaynakOrani(cumle, kaynak.Kokler, OzetAciklamaKokleri);
        if (oran is double o && o < EnAzKaynakOrani)
            return Ret(OzetRetNedeni.DisBilgi, $"Cümledeki kelimelerin yalnızca %{o * 100:0}'i bölüm metninde geçiyor.");

        return OzetDogrulamaSonucu.Tamam;
    }

    /// <summary>Rakamla yazılmış sayılar (ayraçsız biçimde: "10.000" ile "10000" aynı) ve yazıyla sayı/ay adları.</summary>
    internal static HashSet<string> SayilariBul(string metin)
    {
        var sonuc = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match m in Sayi.Matches(metin))
            sonuc.Add(m.Value.Replace(".", "").Replace(",", ""));
        foreach (Match m in Kelime.Matches(metin.ToLower(Tr)))
        {
            var k = Govde(m.Value);
            var eslesen = SayiKelimeleri.FirstOrDefault(s => k == s || (s.Length >= 4 && k.StartsWith(s, StringComparison.Ordinal)));
            if (eslesen is not null) sonuc.Add(eslesen);
        }
        return sonuc;
    }

    /// <summary>
    /// Büyük harfle başlayan (cümle başı hariç) kelimeler ve en az iki büyük harften oluşan kısaltmalar.
    /// Kesme işaretinden sonraki ek atılır: "Ankara'da" → "Ankara".
    /// </summary>
    internal static IEnumerable<string> OzelIsimler(string cumle)
    {
        var kelimeler = Kelime.Matches(cumle).Select(m => Govde(m.Value)).ToList();
        for (int i = 0; i < kelimeler.Count; i++)
        {
            var k = kelimeler[i];
            if (k.Length == 0 || !char.IsLetter(k[0])) continue;
            bool kisaltma = k.Length >= 2 && k.Count(char.IsUpper) >= 2 && k.Where(char.IsLetter).All(char.IsUpper);
            if (kisaltma || (i > 0 && char.IsUpper(k[0]))) yield return k;
        }
    }

    private static string Govde(string kelime)
    {
        int k = kelime.IndexOfAny(['\'', '’']);
        return k > 0 ? kelime[..k] : kelime;
    }

    /// <summary>Kelime metinde bir kelimenin başında geçiyor mu (Türkçe ekler için: "Ankara" → "ankara'da", "ankaranın").</summary>
    private static bool MetindeKelimeVar(string kelime, string normalMetin)
    {
        var k = kelime.ToLower(Tr);
        int i = 0;
        while ((i = normalMetin.IndexOf(k, i, StringComparison.Ordinal)) >= 0)
        {
            if (i == 0 || !char.IsLetterOrDigit(normalMetin[i - 1])) return true;
            i++;
        }
        return false;
    }

    internal static bool OlumsuzMu(string metin) =>
        Kelime.Matches(metin.ToLower(Tr)).Select(m => m.Value).Any(k =>
        {
            var g = Govde(k);
            return OlumsuzKelimeler.Contains(g) || g.StartsWith("değil", StringComparison.Ordinal) || OlumsuzEk.IsMatch(g);
        });

    private static OzetDogrulamaSonucu Ret(OzetRetNedeni n, string a) => new(false, n, a);
}
