using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using SesliAsistan.YapayZeka.Olcum;

namespace SesliAsistan.YapayZeka.Hafta7.Olcum;

/// <param name="KayipOrani">Referanstaki kelimelerden çıkarılan metinde bulunamayanların oranı (0–1).</param>
public record IcerikKaybiSonucu(int ReferansKelime, int CikarilanKelime, int Eslesen, double KayipOrani,
    IReadOnlyList<(string Kelime, int Eksik)> EnCokKaybolan);

/// <summary>
/// Gereksinim: "metin çıkarmada içerik kaybı &lt; %5".
/// Ölçüm, sıradan bağımsız kelime torbası duyarlılığıdır: referanstaki her kelime, çıkarılan metinde
/// en fazla bulunduğu sayı kadar eşleşir. Kayıp = 1 − eşleşen / referans kelime sayısı.
/// Kökleme yapılmaz; ekleri bozulan kelime de kayıp sayılır.
/// </summary>
public static class IcerikKaybi
{
    public static IcerikKaybiSonucu Hesapla(string referans, string cikarilan, int enCokKaybolanAdet = 15)
    {
        var r = Rouge.Parcala(referans, kok: false);
        var c = Rouge.Parcala(cikarilan, kok: false);
        var cSay = c.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());
        var rSay = r.GroupBy(x => x).ToDictionary(g => g.Key, g => g.Count());

        int eslesen = 0;
        var kayip = new List<(string, int)>();
        foreach (var (k, n) in rSay)
        {
            var var_ = cSay.TryGetValue(k, out var m) ? Math.Min(n, m) : 0;
            eslesen += var_;
            if (var_ < n) kayip.Add((k, n - var_));
        }

        double oran = r.Count == 0 ? 0 : 1 - (double)eslesen / r.Count;
        return new IcerikKaybiSonucu(r.Count, c.Count, eslesen, oran,
            kayip.OrderByDescending(x => x.Item2).ThenBy(x => x.Item1, StringComparer.Ordinal).Take(enCokKaybolanAdet).ToList());
    }

    /// <summary>
    /// Referans metni okur: .txt/.md doğrudan; .docx için uygulamanın çıkarıcısından bağımsız olarak
    /// word/document.xml içindeki tüm metin (tablolar dahil) alınır.
    /// </summary>
    public static string ReferansOku(string yol)
    {
        var uzanti = Path.GetExtension(yol).ToLowerInvariant();
        if (uzanti is ".txt" or ".md") return File.ReadAllText(yol, Encoding.UTF8);
        if (uzanti != ".docx") throw new ArgumentException("Referans .txt, .md ya da .docx olmalı.");

        using var zip = ZipFile.OpenRead(yol);
        var giris = zip.GetEntry("word/document.xml") ?? throw new ArgumentException("Geçersiz DOCX.");
        using var akis = giris.Open();
        var xml = XDocument.Load(akis);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var sb = new StringBuilder();
        foreach (var p in xml.Descendants(w + "p"))
        {
            foreach (var e in p.Descendants())
            {
                if (e.Name == w + "t") sb.Append(e.Value);
                else if (e.Name == w + "tab") sb.Append(' ');
                else if (e.Name == w + "br") sb.Append('\n');
            }
            sb.Append('\n');
        }
        return Regex.Replace(sb.ToString(), @"[ \t]+", " ");
    }
}
