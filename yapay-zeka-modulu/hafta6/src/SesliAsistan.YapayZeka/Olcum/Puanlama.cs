namespace SesliAsistan.YapayZeka.Olcum;

public record OranSonucu(int Toplam, int Etiketli, int Dogru, double? Oran);

/// <summary>İnsan etiketli tablolardan (E/H) doğruluk oranı hesaplar.</summary>
public static class Puanlama
{
    private static readonly HashSet<string> Evet = new(StringComparer.OrdinalIgnoreCase) { "e", "evet", "1", "d", "doğru", "dogru", "true", "x" };
    private static readonly HashSet<string> Hayir = new(StringComparer.OrdinalIgnoreCase) { "h", "hayır", "hayir", "0", "y", "yanlış", "yanlis", "false" };

    public static bool? Etiket(string? deger)
    {
        var d = deger?.Trim();
        if (string.IsNullOrEmpty(d)) return null;
        if (Evet.Contains(d)) return true;
        if (Hayir.Contains(d)) return false;
        return null;
    }

    public static OranSonucu Hesapla(IEnumerable<Dictionary<string, string>> satirlar, string sutun)
    {
        int toplam = 0, etiketli = 0, dogru = 0;
        foreach (var s in satirlar)
        {
            toplam++;
            var e = Etiket(s.TryGetValue(sutun, out var v) ? v : null);
            if (e is null) continue;
            etiketli++;
            if (e.Value) dogru++;
        }
        return new OranSonucu(toplam, etiketli, dogru, etiketli == 0 ? null : (double)dogru / etiketli);
    }
}
