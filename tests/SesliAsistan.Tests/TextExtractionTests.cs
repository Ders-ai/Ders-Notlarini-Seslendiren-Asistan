using FluentAssertions;
using SesliAsistan.Business.TextExtraction;

namespace SesliAsistan.Tests;

public class TextExtractionTests
{
    [Theory]
    [InlineData("1. GİRİŞ", 1)]
    [InlineData("2.3 Veri Modeli", 2)]
    [InlineData("3.1.2) Birim Testleri", 3)]
    public void Numbered_Headings_AreDetected(string line, int expectedLevel)
    {
        HeadingDetector.TryDetectNumbered(line, out var level).Should().BeTrue();
        level.Should().Be(expectedLevel);
    }

    [Theory]
    [InlineData("Bu bir paragraf cümlesidir ve başlık değildir.")]
    [InlineData("1. 250 ml su eklenir")]
    [InlineData("")]
    public void Plain_Text_IsNotHeading(string line) =>
        HeadingDetector.TryDetectNumbered(line, out _).Should().BeFalse();

    [Theory]
    [InlineData("Heading1", 1)]
    [InlineData("Heading3", 3)]
    [InlineData("Balk2", 2)]   // Türkçe Word'de "Başlık 2" stil kimliği
    [InlineData("Normal", null)]
    public void WordStyles_MapToLevels(string styleId, int? expected) =>
        HeadingDetector.LevelFromWordStyle(styleId).Should().Be(expected);

    [Fact]
    public void SectionBuilder_GroupsParagraphsUnderHeadings_AndLinksParents()
    {
        var blocks = new[]
        {
            new TextBlock("Önsöz metni", null),
            new TextBlock("1. Ağlar", 1),
            new TextBlock("Ağlar hakkında giriş.", null),
            new TextBlock("1.1 TCP", 2),
            new TextBlock("TCP güvenilir iletim sağlar.", null),
            new TextBlock("2. Güvenlik", 1)
        };

        var sections = SectionBuilder.Build(blocks);
        sections.Select(s => s.Title).Should().Equal("Giriş", "1. Ağlar", "1.1 TCP", "2. Güvenlik");
        sections[2].Content.Should().Be("TCP güvenilir iletim sağlar.");

        var linked = SectionBuilder.LinkParents(sections);
        linked[2].ParentIndex.Should().Be(1); // "1.1 TCP" → "1. Ağlar"
        linked[3].ParentIndex.Should().BeNull();
    }

    [Fact]
    public void LinkParents_NormalizesSkippedLevels()
    {
        var sections = new[]
        {
            new ExtractedSection("A", 1, ""),
            new ExtractedSection("A.x.y", 3, "") // 1 → 3 atlaması
        };

        var linked = SectionBuilder.LinkParents(sections);
        linked[1].Section.Level.Should().Be(2);
        linked[1].ParentIndex.Should().Be(0);
    }

    // ---- Boş bölümlerin temizlenmesi (içindekiler ve madde satırları) ----

    private static ExtractedSection S(string title, int level, int chars) => new(title, level, new string('a', chars));

    [Fact]
    public void RemoveEmptySections_DropsTableOfContents_AndFoldsEmptyItems()
    {
        // "Dijital Dönüşüm Vize Çalışma Notu" PDF'inin bölüm yapısı (kısaltılmış)
        var sections = new[]
        {
            S("Giriş", 1, 81),
            S("01 Temel mantık ve çalışma sırası", 1, 599),
            S("2 Sanayi devrimleri; Endüstri 4.0 ve 5.0", 1, 0),   // içindekiler
            S("3 Temel ve altyapı bileşenleri", 1, 0),
            S("4 Bulut bilişim; SaaS, PaaS, IaaS", 1, 0),
            S("5 IoT, yapay zekâ, dijital ikiz", 1, 0),
            S("02 Endüstri 4.0 ve Endüstri 5.0", 1, 25),
            S("1.0 Su ve buhar gücüyle mekanikleşme", 2, 0),      // madde satırları
            S("2.0 Elektrikle seri üretim", 2, 0),
            S("4.0 Bağlantılı, veriyle yönetilen akıllı sistemler", 2, 1137),
            S("03 Bileşenler ve dönüşümün hızlanması", 1, 1727),
            S("04 Bulut bilişim: SaaS, PaaS, IaaS", 1, 1873),
            S("05 Akıllı sistemler", 1, 1562),
            S("2. Karar Projeleri analiz etme", 1, 36),
            S("3. Uygulama Önce pilot uygulama", 1, 0),
            S("4. Öğrenme ve öğrendiğini", 1, 1348),
        };

        var cleaned = SectionBuilder.RemoveEmptySections(sections);

        cleaned.Should().OnlyContain(s => !string.IsNullOrWhiteSpace(s.Content));
        cleaned.Select(s => s.Title).Should().NotContain(t => t.StartsWith("2 Sanayi") || t.StartsWith("3 Temel") || t.StartsWith("1.0") || t.StartsWith("3. Uygulama"));
        // Madde satırları önceki bölümde sesli okunur
        cleaned.Single(s => s.Title.StartsWith("02 Endüstri")).Content.Should().Contain("1.0 Su ve buhar gücüyle mekanikleşme").And.Contain("2.0 Elektrikle seri üretim");
        cleaned.Single(s => s.Title.StartsWith("2. Karar")).Content.Should().EndWith("3. Uygulama Önce pilot uygulama");
        cleaned.Should().HaveCount(9);
    }

    [Fact]
    public void RemoveEmptySections_KeepsEmptyParentWithChildren()
    {
        var sections = new[]
        {
            S("1. Ağlar", 1, 0),
            S("1.1 TCP", 2, 40),
            S("1.2 UDP", 2, 30),
        };

        var cleaned = SectionBuilder.RemoveEmptySections(sections);

        cleaned.Select(s => s.Title).Should().Equal("1. Ağlar", "1.1 TCP", "1.2 UDP");
    }

    [Fact]
    public void RemoveEmptySections_KeepsShortNumberedRunsThatAreNotTableOfContents()
    {
        // Numaralı ama belgede tekrar etmeyen boş satırlar içindekiler sayılmaz; önceki bölüme eklenir
        var sections = new[]
        {
            S("Adımlar", 1, 20),
            S("1 Hazırlık", 1, 0),
            S("2 Karar", 1, 0),
            S("3 Uygulama", 1, 0),
            S("Sonuç", 1, 50),
        };

        var cleaned = SectionBuilder.RemoveEmptySections(sections);

        cleaned.Select(s => s.Title).Should().Equal("Adımlar", "Sonuç");
        cleaned[0].Content.Should().Contain("1 Hazırlık").And.Contain("3 Uygulama");
    }

    [Theory]
    [InlineData("02 Endüstri 4.0", 2)]
    [InlineData("3. Uygulama", 3)]
    [InlineData("14) Sorular", 14)]
    [InlineData("1.0 Su ve buhar", null)]
    [InlineData("Giriş", null)]
    public void NumberOf_ReadsLeadingSectionNumber(string title, int? expected) =>
        SectionBuilder.NumberOf(title).Should().Be(expected);
}
