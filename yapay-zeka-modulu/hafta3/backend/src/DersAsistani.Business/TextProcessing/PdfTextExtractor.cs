using System.Text;
using System.Text.RegularExpressions;
using DersAsistani.Entities.Enums;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;
using UglyToad.PdfPig.Exceptions;

namespace DersAsistani.Business.TextProcessing;

/// <summary>
/// PdfPig ile PDF'ten okuma sırasını koruyarak metin çıkarır.
/// PDF'lerde stil bilgisi olmadığından başlıklar <see cref="HeadingDetector.GetNumberedHeadingLevel"/> ile bulunur;
/// her sayfada tekrar eden üst/alt bilgi satırları ve sayfa numaraları ayıklanır.
/// </summary>
public sealed partial class PdfTextExtractor : ITextExtractor
{
    public DocumentFileType FileType => DocumentFileType.Pdf;

    [GeneratedRegex(@"^(?:(?:sayfa|page)\s*)?\d{1,4}(?:\s*(?:/|of|-)\s*\d{1,4})?$|^-\s*\d{1,4}\s*-$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PageNumberRegex();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    public ExtractedDocument Extract(Stream content)
    {
        List<List<string>> pages;
        try
        {
            using var pdf = PdfDocument.Open(content);
            pages = pdf.GetPages()
                .Select(page => ContentOrderTextExtractor.GetText(page)
                    .Split('\n')
                    .Select(l => WhitespaceRegex().Replace(l, " ").Trim())
                    .ToList())
                .ToList();
        }
        catch (PdfDocumentEncryptedException ex)
        {
            throw new DocumentExtractionException("PDF şifreli olduğu için okunamadı. Lütfen şifresiz bir kopya yükleyin.", ex);
        }
        catch (Exception ex) when (ex is not DocumentExtractionException)
        {
            throw new DocumentExtractionException("PDF dosyası okunamadı; dosya bozuk olabilir.", ex);
        }

        var repeated = FindRepeatedHeaderFooterLines(pages);
        var blocks = new List<TextBlock>();

        for (var p = 0; p < pages.Count; p++)
        {
            var paragraph = new StringBuilder();

            void FlushParagraph()
            {
                if (paragraph.Length > 0)
                    blocks.Add(new TextBlock(paragraph.ToString(), p + 1));
                paragraph.Clear();
            }

            foreach (var line in pages[p])
            {
                if (line.Length == 0)
                {
                    FlushParagraph(); // boş satır = paragraf sonu
                    continue;
                }
                if (PageNumberRegex().IsMatch(line) || repeated.Contains(line))
                    continue;

                var level = HeadingDetector.GetNumberedHeadingLevel(line);
                if (level is not null)
                {
                    FlushParagraph();
                    blocks.Add(new TextBlock(line, p + 1, level));
                    continue;
                }

                AppendLine(paragraph, line);
            }
            FlushParagraph();
        }

        return new ExtractedDocument(blocks, pages.Count);
    }

    /// <summary>Satır sonunda tireyle bölünmüş kelimeleri birleştirir ("öğren-" + "me" → "öğrenme").</summary>
    private static void AppendLine(StringBuilder paragraph, string line)
    {
        if (paragraph.Length == 0)
        {
            paragraph.Append(line);
            return;
        }
        if (paragraph[^1] == '-' && paragraph.Length > 1 && char.IsLetter(paragraph[^2]) && char.IsLower(line[0]))
        {
            paragraph.Length--;
            paragraph.Append(line);
            return;
        }
        paragraph.Append(' ').Append(line);
    }

    /// <summary>
    /// Sayfaların en az yarısında (ve en az 3 sayfada) ilk veya son 2 satırda aynen tekrar eden satırlar
    /// üst/alt bilgi kabul edilir (ör. ders adı, üniversite adı).
    /// </summary>
    internal static HashSet<string> FindRepeatedHeaderFooterLines(IReadOnlyList<IReadOnlyList<string>> pages)
    {
        if (pages.Count < 3)
            return [];

        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var page in pages)
        {
            var nonEmpty = page.Where(l => l.Length > 0).ToList();
            var edges = nonEmpty.Take(2).Concat(nonEmpty.TakeLast(2)).Distinct(StringComparer.Ordinal);
            foreach (var line in edges)
                counts[line] = counts.GetValueOrDefault(line) + 1;
        }

        var threshold = Math.Max(3, (int)Math.Ceiling(pages.Count / 2.0));
        return counts.Where(kv => kv.Value >= threshold).Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);
    }

    private static HashSet<string> FindRepeatedHeaderFooterLines(List<List<string>> pages) =>
        FindRepeatedHeaderFooterLines(pages.Cast<IReadOnlyList<string>>().ToList());
}
