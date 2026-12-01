using System.Text.Json;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.TextExtraction;

namespace SesliAsistan.Degerlendirme;

public record Bolum(string Id, string Baslik, string Metin);

/// <summary>Bölümleri JSON dosyasından ya da doğrudan PDF/DOCX belgesinden (uygulamanın kendi çıkarıcısıyla) okur.</summary>
public static class Bolumler
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static async Task<List<Bolum>> OkuAsync(string yol)
    {
        var uzanti = Path.GetExtension(yol).ToLowerInvariant();
        if (uzanti == ".json")
        {
            var liste = JsonSerializer.Deserialize<List<Bolum>>(await File.ReadAllTextAsync(yol), Json) ?? new();
            return liste.Where(b => !string.IsNullOrWhiteSpace(b.Metin)).ToList();
        }

        ITextExtractor cikarici = uzanti switch
        {
            ".pdf" => new PdfTextExtractor(),
            ".docx" => new DocxTextExtractor(),
            _ => throw new ArgumentException($"Desteklenmeyen dosya: {yol} (.json, .pdf, .docx)")
        };
        await using var akis = File.OpenRead(yol);
        var sonuc = await cikarici.ExtractAsync(akis);
        var ad = Path.GetFileNameWithoutExtension(yol);
        return sonuc.Sections
            .Where(s => !string.IsNullOrWhiteSpace(s.Content))
            .Select((s, i) => new Bolum($"{ad}#{i + 1}", s.Title, s.Content))
            .ToList();
    }
}
