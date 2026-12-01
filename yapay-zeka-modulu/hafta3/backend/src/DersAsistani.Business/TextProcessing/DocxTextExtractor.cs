using DersAsistani.Entities.Enums;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace DersAsistani.Business.TextProcessing;

/// <summary>
/// Microsoft OpenXML SDK ile .docx'ten metin çıkarır. Başlıklar paragraf stilinden okunur:
/// İngilizce Word'de "Heading1", Türkçe Word'de "Balk1" stil kimliği gelir; ikisi de tanınır.
/// Stil kimliği tanınmazsa paragrafın veya stilin anahat düzeyine (outline level) bakılır.
/// </summary>
public sealed class DocxTextExtractor : ITextExtractor
{
    public DocumentFileType FileType => DocumentFileType.Docx;

    public ExtractedDocument Extract(Stream content)
    {
        WordprocessingDocument word;
        try
        {
            word = WordprocessingDocument.Open(content, isEditable: false);
        }
        catch (Exception ex)
        {
            throw new DocumentExtractionException("Word dosyası okunamadı; dosya bozuk veya şifreli olabilir.", ex);
        }

        using (word)
        {
            var main = word.MainDocumentPart;
            var body = main?.Document?.Body;
            if (body is null)
                return new ExtractedDocument([], 1);

            var styleOutlineLevels = ReadStyleOutlineLevels(main!);
            var blocks = new List<TextBlock>();

            foreach (var paragraph in body.Descendants<Paragraph>())
            {
                var text = GetParagraphText(paragraph);
                if (string.IsNullOrWhiteSpace(text))
                    continue;

                var properties = paragraph.ParagraphProperties;
                var styleId = properties?.ParagraphStyleId?.Val?.Value;

                var level = HeadingDetector.GetStyleHeadingLevel(styleId)
                    ?? HeadingDetector.FromOutlineLevel(properties?.OutlineLevel?.Val?.Value)
                    ?? (styleId is not null && styleOutlineLevels.TryGetValue(styleId, out var styleLevel)
                        ? HeadingDetector.FromOutlineLevel(styleLevel)
                        : null);

                // Tablo içindeki satırlar başlık sayılmaz; uzun "başlık" paragrafları da gövde metnidir.
                if (level is not null && (text.Length > HeadingDetector.MaxHeadingLength || paragraph.Ancestors<TableCell>().Any()))
                    level = null;

                blocks.Add(new TextBlock(text, 1, level));
            }

            return new ExtractedDocument(blocks, 1);
        }
    }

    private static string GetParagraphText(Paragraph paragraph)
    {
        var parts = paragraph.Descendants().Select(e => e switch
        {
            Text t => t.Text,
            TabChar => " ",
            Break => " ",
            _ => null
        }).Where(s => s is not null);
        return string.Join(string.Empty, parts).Trim();
    }

    /// <summary>Stil tanımlarındaki anahat düzeyleri (özel adlı başlık stilleri için).</summary>
    private static Dictionary<string, int> ReadStyleOutlineLevels(MainDocumentPart main)
    {
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var styles = main.StyleDefinitionsPart?.Styles?.Elements<Style>() ?? [];
        foreach (var style in styles)
        {
            var id = style.StyleId?.Value;
            var outline = style.StyleParagraphProperties?.OutlineLevel?.Val?.Value;
            if (id is not null && outline is not null)
                result[id] = outline.Value;
        }
        return result;
    }
}
