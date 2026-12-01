using System.Text;
using System.Text.Json;

namespace SesliAsistan.YapayZeka.Hafta7.Kartlar;

/// <summary>Kullanıcının bir kartta yaptığı düzeltme. Tanım kalıplarını geliştirmek için saklanır.</summary>
public record KartDuzeltmesi(
    string Terim,
    string EskiTanim,
    string YeniTanim,
    TanimKaynagi EskiKaynak,
    DateTimeOffset Zaman);

public interface IKartDuzeltmeDeposu
{
    Task KaydetAsync(KartDuzeltmesi duzeltme, CancellationToken ct = default);
    Task<IReadOnlyList<KartDuzeltmesi>> TumuAsync(CancellationToken ct = default);
}

/// <summary>
/// Düzeltmeleri satır başına bir JSON (JSONL) olarak dosyaya ekler. Kişisel veri tutmaz
/// (kullanıcı kimliği yok, yalnızca terim ve tanımlar).
/// </summary>
public class JsonlKartDuzeltmeDeposu : IKartDuzeltmeDeposu
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = false };
    private readonly string _yol;
    private readonly SemaphoreSlim _kilit = new(1, 1);

    public JsonlKartDuzeltmeDeposu(string yol) => _yol = yol;

    public async Task KaydetAsync(KartDuzeltmesi duzeltme, CancellationToken ct = default)
    {
        if (string.Equals(duzeltme.EskiTanim?.Trim(), duzeltme.YeniTanim?.Trim(), StringComparison.Ordinal))
            return; // değişiklik yok
        var dizin = Path.GetDirectoryName(Path.GetFullPath(_yol));
        if (!string.IsNullOrEmpty(dizin)) Directory.CreateDirectory(dizin);
        await _kilit.WaitAsync(ct);
        try
        {
            await File.AppendAllTextAsync(_yol, JsonSerializer.Serialize(duzeltme, Json) + "\n", Encoding.UTF8, ct);
        }
        finally { _kilit.Release(); }
    }

    public async Task<IReadOnlyList<KartDuzeltmesi>> TumuAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_yol)) return Array.Empty<KartDuzeltmesi>();
        var liste = new List<KartDuzeltmesi>();
        foreach (var satir in await File.ReadAllLinesAsync(_yol, Encoding.UTF8, ct))
        {
            if (string.IsNullOrWhiteSpace(satir)) continue;
            try
            {
                var d = JsonSerializer.Deserialize<KartDuzeltmesi>(satir, Json);
                if (d is not null) liste.Add(d);
            }
            catch (JsonException) { /* bozuk satırı atla */ }
        }
        return liste;
    }
}
