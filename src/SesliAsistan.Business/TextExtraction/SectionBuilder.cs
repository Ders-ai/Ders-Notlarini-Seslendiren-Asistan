using System.Text;
using System.Text.RegularExpressions;

namespace SesliAsistan.Business.TextExtraction;

/// <summary>Düz blok listesini başlık + içerik bölümlerine dönüştürür.</summary>
public static class SectionBuilder
{
    public const string IntroTitle = "Giriş";

    public static IReadOnlyList<ExtractedSection> Build(IEnumerable<TextBlock> blocks)
    {
        var sections = new List<(string Title, int Level, StringBuilder Content)>();

        foreach (var block in blocks)
        {
            var text = block.Text.Trim();
            if (text.Length == 0) continue;

            if (block.HeadingLevel is int level)
            {
                sections.Add((text, Math.Clamp(level, 1, 6), new StringBuilder()));
                continue;
            }

            // Belge başında başlıksız metin varsa "Giriş" bölümü aç
            if (sections.Count == 0) sections.Add((IntroTitle, 1, new StringBuilder()));

            var current = sections[^1].Content;
            if (current.Length > 0) current.AppendLine();
            current.Append(text);
        }

        return sections
            .Select(s => new ExtractedSection(s.Title, s.Level, s.Content.ToString()))
            .ToList();
    }

    /// <summary>
    /// Metni boş bölümleri temizler; böylece konu akışında sesi olmayan bölüm kalmaz:
    /// 1. İçindekiler: arka arkaya en az 3 boş, numaralı başlık varsa ve bu numaralar belgenin devamında gerçek
    ///    başlık olarak tekrar ediyorsa (ör. "3 Bulut bilişim" … sonra "03 Bulut bilişim: SaaS…") liste atılır.
    /// 2. Metni boş, alt başlığı da olmayan satırlar (ör. "1.0 Su ve buhar gücü", "3. Uygulama …") ayrı bölüm
    ///    olmaz; bir önceki bölümün metnine satır olarak eklenir ve sesli okunur.
    /// Alt başlıkları olan boş başlıklar grup başlığı olarak kalır.
    /// </summary>
    public static IReadOnlyList<ExtractedSection> RemoveEmptySections(IReadOnlyList<ExtractedSection> sections)
    {
        var list = DropTableOfContents(sections);
        var result = new List<ExtractedSection>(list.Count);
        string? carry = null; // Önünde bölüm olmayan boş satırlar bir sonraki bölümün başına eklenir

        for (var i = 0; i < list.Count; i++)
        {
            var s = list[i];
            var hasChildren = i + 1 < list.Count && list[i + 1].Level > s.Level;
            if (!IsEmpty(s) || hasChildren)
            {
                result.Add(carry is null ? s : s with { Content = Join(carry, s.Content) });
                carry = null;
                continue;
            }

            if (result.Count > 0)
                result[^1] = result[^1] with { Content = Join(result[^1].Content, s.Title) };
            else
                carry = carry is null ? s.Title : Join(carry, s.Title);
        }

        // Belgede yalnızca boş başlıklar varsa en azından başlıklar okunur
        if (carry is not null) result.Add(new ExtractedSection(IntroTitle, 1, carry));
        return result;
    }

    private static readonly Regex LeadingNumber = new(@"^(\d{1,3})(?:[.)])?\s", RegexOptions.Compiled);

    /// <summary>"02 Endüstri" → 2, "3. Uygulama" → 3; "1.0 Su" gibi ondalıklı numaralar sayılmaz.</summary>
    internal static int? NumberOf(string title)
    {
        var m = LeadingNumber.Match(title.Trim());
        return m.Success ? int.Parse(m.Groups[1].Value) : null;
    }

    private static List<ExtractedSection> DropTableOfContents(IReadOnlyList<ExtractedSection> sections)
    {
        var drop = new bool[sections.Count];
        var i = 0;
        while (i < sections.Count)
        {
            // Boş, alt başlıksız ve numaralı başlıklardan oluşan ardışık diziyi bul
            var start = i;
            while (i < sections.Count && IsEmpty(sections[i]) && NumberOf(sections[i].Title) is not null
                   && !(i + 1 < sections.Count && sections[i + 1].Level > sections[i].Level))
                i++;

            var length = i - start;
            if (length >= 3)
            {
                var later = sections.Skip(i).Select(s => NumberOf(s.Title)).Where(n => n is not null).ToHashSet();
                var matched = Enumerable.Range(start, length).Count(k => later.Contains(NumberOf(sections[k].Title)));
                if (matched * 10 >= length * 6)
                    for (var k = start; k < i; k++) drop[k] = true;
            }

            if (i == start) i++;
        }

        return sections.Where((_, k) => !drop[k]).ToList();
    }

    private static bool IsEmpty(ExtractedSection s) => string.IsNullOrWhiteSpace(s.Content);

    private static string Join(string a, string b) =>
        string.IsNullOrWhiteSpace(a) ? b.Trim() : string.IsNullOrWhiteSpace(b) ? a.Trim() : a.TrimEnd() + Environment.NewLine + b.Trim();

    /// <summary>
    /// Seviyeleri ardışık olmayan başlıkları (ör. 1 → 3) düzeltir; böylece ağaçta boş ara düğüm oluşmaz.
    /// Dönen liste: (bölüm, ebeveyn indeksi veya null).
    /// </summary>
    public static IReadOnlyList<(ExtractedSection Section, int? ParentIndex)> LinkParents(IReadOnlyList<ExtractedSection> sections)
    {
        var result = new List<(ExtractedSection, int?)>(sections.Count);
        var stack = new Stack<(int Index, int Level)>();

        for (var i = 0; i < sections.Count; i++)
        {
            var level = sections[i].Level;
            while (stack.Count > 0 && stack.Peek().Level >= level) stack.Pop();

            int? parent = stack.Count > 0 ? stack.Peek().Index : null;
            var normalizedLevel = stack.Count + 1;
            result.Add((sections[i] with { Level = normalizedLevel }, parent));
            stack.Push((i, level));
        }

        return result;
    }
}
