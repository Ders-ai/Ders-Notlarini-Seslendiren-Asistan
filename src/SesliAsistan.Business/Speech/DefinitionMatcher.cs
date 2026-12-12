using System.Text.RegularExpressions;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.Business.Speech;

public interface IDefinitionMatcher
{
    string? FindDefinition(string term, string text);

    /// <summary>Tanımı ve tanımın bir kalıpla mı (yüksek güven) yoksa kavramın geçtiği cümleden mi bulunduğunu döner.</summary>
    DefinitionMatch? Match(string term, string text);
}

/// <param name="Definition">Kartın arka yüzü.</param>
/// <param name="FromPattern">"X: …", "… denir", "… adlandırılır" veya "-dır/-dir" kalıbıyla bulunduysa true.</param>
public record DefinitionMatch(string Definition, bool FromPattern);

public class DefinitionMatcher : IDefinitionMatcher
{
    // Türkçe tanım ekleri: -dır/-dir/-dur/-dür/-tır/-tir/-tur/-tür
    private static readonly Regex CopulaRegex = new(
        @"(?:dır|dir|dur|dür|tır|tir|tur|tür)\b",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public string? FindDefinition(string term, string text) => Match(term, text)?.Definition;

    public DefinitionMatch? Match(string term, string text)
    {
        if (string.IsNullOrWhiteSpace(term) || string.IsNullOrWhiteSpace(text))
            return null;

        var sentences = TextChunker.SplitIntoSentences(text);
        if (sentences.Count == 0) return null;

        var termStem = KeyTermExtractor.GetF5Stem(term);
        var escapedTerm = Regex.Escape(term);

        // 1. "X: Tanım..." kalıbı (İki nokta üst üste)
        var colonPattern = new Regex($@"^{escapedTerm}\s*:\s*(.+)$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
        var colonMatch = colonPattern.Match(text);
        if (colonMatch.Success)
        {
            var def = colonMatch.Groups[1].Value.Trim();
            if (!string.IsNullOrEmpty(def)) return new DefinitionMatch(def, true);
        }

        // 2. "... denir" kalıbı
        foreach (var sentence in sentences)
        {
            if (ContainsTerm(sentence, term, termStem) &&
                Regex.IsMatch(sentence, @"\bdenir\b", RegexOptions.IgnoreCase))
            {
                return new DefinitionMatch(CleanSentence(sentence), true);
            }
        }

        // 3. "... olarak adlandırılır" kalıbı
        foreach (var sentence in sentences)
        {
            if (ContainsTerm(sentence, term, termStem) &&
                Regex.IsMatch(sentence, @"\b(?:olarak\s+)?adlandırılır\b", RegexOptions.IgnoreCase))
            {
                return new DefinitionMatch(CleanSentence(sentence), true);
            }
        }

        // 4. "... -dır/-dir/-dur/-dür/-tır/-tir/-tur/-tür" ek varyantları kalıbı
        foreach (var sentence in sentences)
        {
            if (ContainsTerm(sentence, term, termStem) && CopulaRegex.IsMatch(sentence))
            {
                return new DefinitionMatch(CleanSentence(sentence), true);
            }
        }

        // 5. Fallback: Kalıp bulunamadığında terimin geçtiği en uygun (en yüksek puanlı/anlamlı) cümleyi seç
        var candidateSentences = sentences
            .Where(s => ContainsTerm(s, term, termStem))
            .ToList();

        if (candidateSentences.Count > 0)
        {
            // En uzun ve bilgilendirici cümleyi seç (veya ilk geçen açıklayıcı cümle)
            var best = candidateSentences.OrderByDescending(s => s.Length).First();
            return new DefinitionMatch(CleanSentence(best), false);
        }

        return null;
    }

    private static bool ContainsTerm(string sentence, string term, string termStem)
    {
        if (sentence.Contains(term, StringComparison.OrdinalIgnoreCase))
            return true;

        var words = Regex.Split(sentence.ToLowerInvariant(), @"[^\p{L}0-9]+");
        return words.Any(w => KeyTermExtractor.GetF5Stem(w).Equals(termStem, StringComparison.OrdinalIgnoreCase));
    }

    private static string CleanSentence(string sentence)
    {
        var clean = sentence.Trim();
        if (!clean.EndsWith('.') && !clean.EndsWith('!') && !clean.EndsWith('?'))
            clean += ".";
        return clean;
    }
}
