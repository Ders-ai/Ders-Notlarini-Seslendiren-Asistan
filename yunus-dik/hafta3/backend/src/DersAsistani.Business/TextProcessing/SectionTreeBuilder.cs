using DersAsistani.Entities.Dtos;

namespace DersAsistani.Business.TextProcessing;

/// <summary>
/// Düz blok listesinden konu ağacı (zihin haritası) kurar. Yığın (stack) algoritması kullanılır:
/// her başlık, kendinden daha üst seviyedeki son başlığın çocuğu olur. Atlanan seviyeler
/// (ör. 1'den doğrudan 3'e geçiş) normalize edilir; böylece ağaçta boş ara düğüm oluşmaz.
/// </summary>
public static class SectionTreeBuilder
{
    public const string IntroductionTitle = "Ön Bilgiler";
    public const string WholeDocumentTitle = "Tüm Metin";

    public static List<SectionInput> Build(ExtractedDocument document)
    {
        if (!document.HasText)
            return [];

        return document.HasHeadings ? BuildFromHeadings(document.Blocks) : BuildWithoutHeadings(document);
    }

    private static List<SectionInput> BuildFromHeadings(IReadOnlyList<TextBlock> blocks)
    {
        var roots = new List<Node>();
        var stack = new Stack<Node>();
        var preamble = new List<string>();

        foreach (var block in blocks)
        {
            if (block.IsHeading)
            {
                var rawLevel = block.HeadingLevel!.Value;
                // Aynı veya daha derin seviyedeki başlıklar kapanır.
                while (stack.Count > 0 && stack.Peek().RawLevel >= rawLevel)
                    stack.Pop();

                var node = new Node(block.Text, rawLevel);
                if (stack.Count == 0) roots.Add(node);
                else stack.Peek().Children.Add(node);
                stack.Push(node);
            }
            else if (stack.Count > 0)
            {
                stack.Peek().Paragraphs.Add(block.Text);
            }
            else
            {
                preamble.Add(block.Text); // ilk başlıktan önceki metin
            }
        }

        if (preamble.Count > 0)
            roots.Insert(0, new Node(IntroductionTitle, 1).WithParagraphs(preamble));

        return roots.Select(ToInput).ToList();
    }

    /// <summary>Başlık bulunamazsa: çok sayfalı belgede her sayfa bir bölüm, tek sayfada tek bölüm.</summary>
    private static List<SectionInput> BuildWithoutHeadings(ExtractedDocument document)
    {
        var textBlocks = document.Blocks.Where(b => !string.IsNullOrWhiteSpace(b.Text)).ToList();
        if (document.PageCount <= 1)
            return [new SectionInput(WholeDocumentTitle, Join(textBlocks.Select(b => b.Text)), [])];

        return textBlocks
            .GroupBy(b => b.PageNumber)
            .OrderBy(g => g.Key)
            .Select(g => new SectionInput($"Sayfa {g.Key}", Join(g.Select(b => b.Text)), []))
            .ToList();
    }

    private static SectionInput ToInput(Node node) =>
        new(node.Title, Join(node.Paragraphs), node.Children.Select(ToInput).ToList());

    private static string Join(IEnumerable<string> paragraphs) => string.Join("\n\n", paragraphs);

    private sealed class Node(string title, int rawLevel)
    {
        public string Title { get; } = title;
        public int RawLevel { get; } = rawLevel;
        public List<string> Paragraphs { get; } = [];
        public List<Node> Children { get; } = [];

        public Node WithParagraphs(IEnumerable<string> paragraphs)
        {
            Paragraphs.AddRange(paragraphs);
            return this;
        }
    }
}
