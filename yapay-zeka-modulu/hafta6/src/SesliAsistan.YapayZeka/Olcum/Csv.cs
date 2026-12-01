using System.Text;

namespace SesliAsistan.YapayZeka.Olcum;

/// <summary>Excel'de Türkçe karakterlerle doğru açılan (UTF-8 BOM, ';' ayraçlı) basit CSV okuma/yazma.</summary>
public static class Csv
{
    public const char Ayrac = ';';

    public static string Kacis(string? deger)
    {
        deger ??= string.Empty;
        if (deger.IndexOfAny(new[] { Ayrac, '"', '\n', '\r' }) >= 0)
            return "\"" + deger.Replace("\"", "\"\"") + "\"";
        return deger;
    }

    public static void Yaz(string yol, IReadOnlyList<string> basliklar, IEnumerable<IReadOnlyList<string?>> satirlar)
    {
        var dizin = Path.GetDirectoryName(Path.GetFullPath(yol));
        if (!string.IsNullOrEmpty(dizin)) Directory.CreateDirectory(dizin);
        using var w = new StreamWriter(yol, false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        w.WriteLine(string.Join(Ayrac, basliklar.Select(Kacis)));
        foreach (var s in satirlar) w.WriteLine(string.Join(Ayrac, s.Select(Kacis)));
    }

    /// <summary>Başlık satırını anahtar olarak kullanıp her satırı sözlük olarak döndürür.</summary>
    public static List<Dictionary<string, string>> Oku(string yol)
    {
        var metin = File.ReadAllText(yol, Encoding.UTF8);
        var kayitlar = Ayristir(metin);
        if (kayitlar.Count == 0) return new();
        var basliklar = kayitlar[0].Select(b => b.Trim()).ToList();
        var sonuc = new List<Dictionary<string, string>>();
        foreach (var k in kayitlar.Skip(1))
        {
            if (k.All(string.IsNullOrWhiteSpace)) continue;
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < basliklar.Count; i++) d[basliklar[i]] = i < k.Count ? k[i] : string.Empty;
            sonuc.Add(d);
        }
        return sonuc;
    }

    internal static List<List<string>> Ayristir(string metin)
    {
        var satirlar = new List<List<string>>();
        var satir = new List<string>();
        var alan = new StringBuilder();
        bool tirnakta = false;
        // Excel bazen ',' ile kaydeder: ilk satırda ';' yoksa ',' kabul et
        var ilkSatir = metin.Split('\n')[0];
        char ayrac = ilkSatir.Contains(Ayrac) ? Ayrac : ',';

        for (int i = 0; i < metin.Length; i++)
        {
            char c = metin[i];
            if (c == '﻿') continue;
            if (tirnakta)
            {
                if (c == '"')
                {
                    if (i + 1 < metin.Length && metin[i + 1] == '"') { alan.Append('"'); i++; }
                    else tirnakta = false;
                }
                else alan.Append(c);
            }
            else if (c == '"') tirnakta = true;
            else if (c == ayrac) { satir.Add(alan.ToString()); alan.Clear(); }
            else if (c == '\r') { }
            else if (c == '\n') { satir.Add(alan.ToString()); alan.Clear(); satirlar.Add(satir); satir = new(); }
            else alan.Append(c);
        }
        if (alan.Length > 0 || satir.Count > 0) { satir.Add(alan.ToString()); satirlar.Add(satir); }
        return satirlar;
    }
}
