using DersAsistani.Business.TextProcessing;
using DersAsistani.Entities.Enums;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Extensions.Logging.Abstractions;
using PdfPageSize = UglyToad.PdfPig.Content.PageSize;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace DersAsistani.Tests;

/// <summary>Metin çıkarma, başlık tespiti ve konu ağacı (FG-2, FG-5).</summary>
public class TextExtractionTests
{
    private readonly DocumentTextProcessor _processor =
        new([new PdfTextExtractor(), new DocxTextExtractor()], NullLogger<DocumentTextProcessor>.Instance);

    // 1
    [Theory]
    [InlineData("1. Giriş", 1)]
    [InlineData("2.3 Yöntem ve Araçlar", 2)]
    [InlineData("3.1.2) Bulgular", 3)]
    [InlineData("4 Sonuç", 1)]
    public void Numarali_satir_baslik_seviyesine_cevrilir(string line, int expectedLevel)
    {
        Assert.Equal(expectedLevel, HeadingDetector.GetNumberedHeadingLevel(line));
    }

    // 2
    [Theory]
    [InlineData("Bu bölümde öğrenme süreçleri ele alınmaktadır.")]
    [InlineData("1. adımda dosya sisteme yüklenir.")]          // küçük harfle başlayan cümle
    [InlineData("2. Öğrenci dosyayı yükler ve sonucu bekler.")] // nokta ile biten cümle
    [InlineData("2024 yılında yapılan çalışmada yeni bir yöntem önerildi")]
    [InlineData("0. Ön Bilgi")]
    public void Duz_metin_baslik_sayilmaz(string line)
    {
        Assert.Null(HeadingDetector.GetNumberedHeadingLevel(line));
    }

    // 3
    [Theory]
    [InlineData("Heading1", 1)]
    [InlineData("heading 2", 2)]
    [InlineData("Balk1", 1)]   // Türkçe Word "Başlık 1" stilinin kimliği
    [InlineData("Balk3", 3)]
    [InlineData("Title", 1)]
    [InlineData("Normal", null)]
    [InlineData(null, null)]
    public void Word_stil_kimligi_seviyeye_cevrilir(string? styleId, int? expectedLevel)
    {
        Assert.Equal(expectedLevel, HeadingDetector.GetStyleHeadingLevel(styleId));
    }

    // 4
    [Fact]
    public void Bolumler_gruplanir_ve_ebeveyne_baglanir()
    {
        var doc = new ExtractedDocument(
        [
            new("1. Giriş", 1, 1),
            new("Giriş paragrafı.", 1),
            new("1.1 Amaç", 1, 2),
            new("Amaç paragrafı.", 1),
            new("1.2 Kapsam", 1, 2),
            new("2. Yöntem", 2, 1),
            new("Yöntem paragrafı.", 2),
        ], 2);

        var tree = SectionTreeBuilder.Build(doc);

        Assert.Equal(["1. Giriş", "2. Yöntem"], tree.Select(s => s.Title));
        Assert.Equal("Giriş paragrafı.", tree[0].Content);
        Assert.Equal(["1.1 Amaç", "1.2 Kapsam"], tree[0].Children!.Select(s => s.Title));
        Assert.Equal("Amaç paragrafı.", tree[0].Children![0].Content);
        Assert.Equal("Yöntem paragrafı.", tree[1].Content);
    }

    // 5
    [Fact]
    public void Atlanan_seviyeler_normalize_edilir()
    {
        // 1'den doğrudan 3'e geçiş: 3. seviye başlık 1. seviyenin doğrudan çocuğu olur (boş ara düğüm yok).
        var doc = new ExtractedDocument(
        [
            new("1. Giriş", 1, 1),
            new("1.1.1 Ayrıntı", 1, 3),
            new("1.2 Kapsam", 1, 2),
            new("2. Sonuç", 1, 1),
        ], 1);

        var tree = SectionTreeBuilder.Build(doc);

        Assert.Equal(2, tree.Count);
        Assert.Equal(["1.1.1 Ayrıntı", "1.2 Kapsam"], tree[0].Children!.Select(s => s.Title));
        Assert.Empty(tree[0].Children![0].Children!);
    }

    // 6
    [Fact]
    public void Ilk_basliktan_onceki_metin_giris_bolumu_olur()
    {
        var doc = new ExtractedDocument(
        [
            new("Ders: Veri Yapıları", 1),
            new("1. Diziler", 1, 1),
            new("Dizi anlatımı.", 1),
        ], 1);

        var tree = SectionTreeBuilder.Build(doc);

        Assert.Equal(SectionTreeBuilder.IntroductionTitle, tree[0].Title);
        Assert.Equal("Ders: Veri Yapıları", tree[0].Content);
        Assert.Equal("1. Diziler", tree[1].Title);
    }

    // 7
    [Fact]
    public void Basliksiz_cok_sayfali_belgede_her_sayfa_bir_bolum_olur()
    {
        var multiPage = new ExtractedDocument([new("Birinci sayfa.", 1), new("İkinci sayfa.", 2)], 2);
        var singlePage = new ExtractedDocument([new("Tek paragraf.", 1), new("İkinci paragraf.", 1)], 1);

        var pages = SectionTreeBuilder.Build(multiPage);
        var whole = SectionTreeBuilder.Build(singlePage);

        Assert.Equal(["Sayfa 1", "Sayfa 2"], pages.Select(s => s.Title));
        var only = Assert.Single(whole);
        Assert.Equal(SectionTreeBuilder.WholeDocumentTitle, only.Title);
        Assert.Equal("Tek paragraf.\n\nİkinci paragraf.", only.Content);
    }

    // 8
    [Fact]
    public void Word_belgesinde_Heading_ve_Balk_stilleri_konu_agacina_donusur()
    {
        using var docx = BuildDocx(
            ("Balk1", "Giriş"),
            (null, "Ders notlarının seslendirilmesi."),
            ("Heading2", "Amaç"),
            (null, "Öğrenme verimliliğini artırmak."),
            ("Balk1", "Sonuç"),
            (null, "Çalışma tamamlandı."));

        var result = _processor.Process(docx, DocumentFileType.Docx);

        Assert.True(result.Success, result.Error);
        Assert.Equal(["Giriş", "Sonuç"], result.Sections!.Select(s => s.Title));
        Assert.Equal("Ders notlarının seslendirilmesi.", result.Sections![0].Content);
        var child = Assert.Single(result.Sections![0].Children!);
        Assert.Equal("Amaç", child.Title);
        Assert.Equal("Öğrenme verimliliğini artırmak.", child.Content);
    }

    // 9
    [Fact]
    public void Word_belgesinde_ozel_stil_anahat_duzeyinden_taninir()
    {
        // "BolumBasligi" adlı özel stil, stil tanımında anahat düzeyi 0 (= seviye 1) taşır.
        using var docx = BuildDocx(
            customOutlineStyle: "BolumBasligi",
            ("BolumBasligi", "Özel Başlık"),
            (null, "Gövde metni."));

        var result = _processor.Process(docx, DocumentFileType.Docx);

        Assert.True(result.Success, result.Error);
        var section = Assert.Single(result.Sections!);
        Assert.Equal("Özel Başlık", section.Title);
        Assert.Equal("Gövde metni.", section.Content);
    }

    // 10
    [Fact]
    public void Pdf_basliklari_bulunur_ve_tekrar_eden_ust_alt_bilgi_atilir()
    {
        using var pdf = BuildPdf(
            ["1. Introduction", "Lecture notes are converted to speech.", "2. Method", "Text is extracted first."],
            ["2.1 Extraction", "PdfPig reads the text in order."],
            ["3. Result", "The topic tree is built."]);

        var result = _processor.Process(pdf, DocumentFileType.Pdf);

        Assert.True(result.Success, result.Error);
        Assert.Equal(["1. Introduction", "2. Method", "3. Result"], result.Sections!.Select(s => s.Title));
        Assert.Equal("Lecture notes are converted to speech.", result.Sections![0].Content);
        Assert.Equal("2.1 Extraction", Assert.Single(result.Sections![1].Children!).Title);
        var allText = string.Join(" ", Flatten(result.Sections!).Select(s => s.Title + " " + s.Content));
        Assert.DoesNotContain("Design Course", allText); // her sayfadaki üst bilgi
        Assert.DoesNotContain("Page ", allText);         // sayfa numaraları
    }

    // 11
    [Fact]
    public void Metinsiz_pdf_anlasilir_hata_ile_basarisiz_olur()
    {
        var builder = new PdfDocumentBuilder();
        builder.AddPage(PdfPageSize.A4); // taranmış belge gibi: metin katmanı yok
        using var pdf = new MemoryStream(builder.Build());

        var result = _processor.Process(pdf, DocumentFileType.Pdf);

        Assert.False(result.Success);
        Assert.Equal(DocumentTextProcessor.NoTextError, result.Error);
    }

    // 12
    [Theory]
    [InlineData(DocumentFileType.Pdf)]
    [InlineData(DocumentFileType.Docx)]
    public void Bozuk_dosya_anlasilir_hata_ile_basarisiz_olur(DocumentFileType type)
    {
        using var junk = new MemoryStream("bu bir belge degil"u8.ToArray());

        var result = _processor.Process(junk, type);

        Assert.False(result.Success);
        Assert.Contains("okunamadı", result.Error);
    }

    // ---- yardımcılar ----

    private static IEnumerable<Entities.Dtos.SectionInput> Flatten(IEnumerable<Entities.Dtos.SectionInput> sections) =>
        sections.SelectMany(s => new[] { s }.Concat(Flatten(s.Children ?? [])));

    private static MemoryStream BuildDocx(params (string? Style, string Text)[] paragraphs) =>
        BuildDocx(null, paragraphs);

    private static MemoryStream BuildDocx(string? customOutlineStyle, params (string? Style, string Text)[] paragraphs)
    {
        var stream = new MemoryStream();
        using (var doc = WordprocessingDocument.Create(stream, WordprocessingDocumentType.Document, autoSave: true))
        {
            var main = doc.AddMainDocumentPart();
            if (customOutlineStyle is not null)
            {
                var stylesPart = main.AddNewPart<StyleDefinitionsPart>();
                stylesPart.Styles = new Styles(new Style(
                    new StyleName { Val = customOutlineStyle },
                    new StyleParagraphProperties(new OutlineLevel { Val = 0 }))
                { Type = StyleValues.Paragraph, StyleId = customOutlineStyle });
            }

            var body = new Body();
            foreach (var (style, text) in paragraphs)
            {
                var paragraph = new Paragraph(new Run(new Text(text)));
                if (style is not null)
                    paragraph.PrependChild(new ParagraphProperties(new ParagraphStyleId { Val = style }));
                body.Append(paragraph);
            }
            main.Document = new Document(body);
        }
        stream.Position = 0;
        return stream;
    }

    /// <summary>Her sayfaya aynı üst bilgiyi ve "Page n" alt bilgisini ekleyerek PDF üretir.</summary>
    private static MemoryStream BuildPdf(params string[][] pages)
    {
        var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        for (var p = 0; p < pages.Length; p++)
        {
            var page = builder.AddPage(PdfPageSize.A4);
            var y = 800.0;
            page.AddText("Computer Engineering Design Course", 9, new PdfPoint(50, y), font);
            y -= 40;
            foreach (var line in pages[p])
            {
                page.AddText(line, 12, new PdfPoint(50, y), font);
                y -= 30;
            }
            page.AddText($"Page {p + 1}", 9, new PdfPoint(280, 40), font);
        }
        return new MemoryStream(builder.Build());
    }
}
