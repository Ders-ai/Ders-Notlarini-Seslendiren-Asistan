using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Options;

namespace SesliAsistan.Business.Speech;

public record QuizValidationResult(bool IsValid, string? ErrorMessage = null);

public interface IQuizValidator
{
    QuizValidationResult ValidateQuestion(QuizQuestionGeneratedDto question, string sourceText);
}

public class QuizValidator : IQuizValidator
{
    public QuizValidationResult ValidateQuestion(QuizQuestionGeneratedDto question, string sourceText)
    {
        if (question is null)
            return new QuizValidationResult(false, "Soru nesnesi boş olamaz.");

        // 1. Soru metni kontrolü
        if (string.IsNullOrWhiteSpace(question.QuestionText))
            return new QuizValidationResult(false, "Soru metni boş olamaz.");

        // 2. Tam 4 seçenek kontrolü
        if (question.Options is null || question.Options.Count != 4)
            return new QuizValidationResult(false, "Soru tam 4 seçenek içermelidir.");

        // 3. Seçeneklerin boş olmaması kontrolü
        if (question.Options.Any(string.IsNullOrWhiteSpace))
            return new QuizValidationResult(false, "Seçenek metinleri boş olamaz.");

        // 4. Tekrar eden seçenek kontrolü
        var distinctOptions = question.Options
            .Select(o => o.Trim().ToLowerInvariant())
            .Distinct()
            .Count();

        if (distinctOptions != 4)
            return new QuizValidationResult(false, "Seçenekler birbirinden farklı olmalıdır; aynı seçenek tekrarlanamaz.");

        // 5. Doğru cevap indeksi kontrolü
        if (question.CorrectOptionIndex < 0 || question.CorrectOptionIndex >= 4)
            return new QuizValidationResult(false, "Doğru seçenek indeksi 0 ile 3 arasında olmalıdır.");

        // 6. Metne dayanak kontrolü (Grounding Check)
        if (!string.IsNullOrWhiteSpace(sourceText))
        {
            var correctOption = question.Options[question.CorrectOptionIndex];
            var correctWords = Regex.Split(correctOption.ToLowerInvariant(), @"[^\p{L}0-9]+")
                .Where(w => w.Length >= 3)
                .ToList();

            var questionWords = Regex.Split(question.QuestionText.ToLowerInvariant(), @"[^\p{L}0-9]+")
                .Where(w => w.Length >= 3)
                .ToList();

            var combinedWords = correctWords.Concat(questionWords).ToList();

            if (combinedWords.Count > 0)
            {
                var sourceWords = Regex.Split(sourceText.ToLowerInvariant(), @"[^\p{L}0-9]+");
                var sourceStems = new HashSet<string>(
                    sourceWords.Where(w => w.Length >= 3).Select(KeyTermExtractor.GetF5Stem),
                    StringComparer.OrdinalIgnoreCase);

                bool hasGroundedTerm = combinedWords.Any(w => sourceStems.Contains(KeyTermExtractor.GetF5Stem(w)));

                if (!hasGroundedTerm)
                {
                    return new QuizValidationResult(false, "Soru veya doğru cevap kaynak metinde yer almamaktadır (dayanak kontrolü başarısız).");
                }
            }
        }

        return new QuizValidationResult(true);
    }
}

public interface IQuizGenerator
{
    Task<IReadOnlyList<QuizQuestionGeneratedDto>> GenerateAsync(string sectionText, int count, CancellationToken ct = default);
}

public class MockQuizGenerator : IQuizGenerator
{
    public Task<IReadOnlyList<QuizQuestionGeneratedDto>> GenerateAsync(string sectionText, int count, CancellationToken ct = default)
    {
        var sentences = TextChunker.SplitIntoSentences(sectionText);
        var questions = new List<QuizQuestionGeneratedDto>();

        int targetCount = Math.Min(count, Math.Max(1, sentences.Count));

        for (int i = 0; i < targetCount; i++)
        {
            var sentence = Regex.Replace(sentences[i % sentences.Count], @"\s+", " ");
            var words = sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var keyWord = words.Length > 0 ? words[0] : "Konu";

            var q = new QuizQuestionGeneratedDto(
                QuestionText: $"{keyWord} ile ilgili aşağıdaki ifadelerden hangisi doğrudur?",
                Options: new List<string>
                {
                    sentence.Trim(),
                    $"Bu konunun {keyWord} kavramıyla hiçbir ilişkisi bulunmamaktadır.",
                    $"{keyWord} yalnızca teorik bir varsayımdan ibarettir.",
                    $"Söz konusu {keyWord} işlemi sistem tarafından desteklenmez."
                },
                CorrectOptionIndex: 0,
                Explanation: $"Kaynak metinde açıkça belirtilmiştir: '{sentence.Trim()}'"
            );

            questions.Add(q);
        }

        return Task.FromResult<IReadOnlyList<QuizQuestionGeneratedDto>>(questions);
    }
}

public class GroqQuizGenerator : IQuizGenerator
{
    private const string Endpoint = "https://api.groq.com/openai/v1/chat/completions";

    /// <summary>429 / 5xx yanıtlarında yapılacak en fazla deneme (üstel geri çekilme: 1 sn, 2 sn, 4 sn).</summary>
    public const int MaxAttempts = 3;

    /// <summary>Doğrulamadan geçen soru sayısı istenenden azsa eksik kadar yapılacak ek istek sayısı.</summary>
    public const int MaxTopUpRounds = 2;

    private static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(10);

    private readonly HttpClient _http;
    private readonly IQuizValidator _validator;
    private readonly ILogger<GroqQuizGenerator> _logger;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly string _model;

    public GroqQuizGenerator(HttpClient http, IQuizValidator validator, ILogger<GroqQuizGenerator> logger,
        IOptions<GroqOptions>? options = null)
        : this(http, validator, logger, Task.Delay, options?.Value.Model)
    {
    }

    /// <summary>Testlerde beklemeyi atlamak için bekleme fonksiyonu dışarıdan verilebilir.</summary>
    internal GroqQuizGenerator(
        HttpClient http,
        IQuizValidator validator,
        ILogger<GroqQuizGenerator> logger,
        Func<TimeSpan, CancellationToken, Task> delay,
        string? model = null)
    {
        _model = string.IsNullOrWhiteSpace(model) ? GroqOptions.DefaultModel : model;
        _http = http;
        _validator = validator;
        _logger = logger;
        _delay = delay;
    }

    public async Task<IReadOnlyList<QuizQuestionGeneratedDto>> GenerateAsync(string sectionText, int count, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(sectionText))
            return Array.Empty<QuizQuestionGeneratedDto>();

        // Eğer API anahtarı ayarlanmamışsa Mock'a düş
        if (_http.DefaultRequestHeaders.Authorization is null)
        {
            _logger.LogWarning("Groq API anahtarı bulunamadı; yerel sahte üreticiye (mock) başvuruluyor.");
            return await new MockQuizGenerator().GenerateAsync(sectionText, count, ct);
        }

        try
        {
            var accepted = new List<QuizQuestionGeneratedDto>();
            var seenQuestions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // İlk istek + eksik kalan sorular için en fazla MaxTopUpRounds ek istek
            for (int round = 0; round <= MaxTopUpRounds && accepted.Count < count; round++)
            {
                var missing = count - accepted.Count;
                var batch = await RequestValidQuestionsAsync(sectionText, missing, seenQuestions, ct);
                if (batch is null) break; // servis kullanılamıyor

                foreach (var q in batch)
                {
                    if (accepted.Count >= count) break;
                    if (seenQuestions.Add(q.QuestionText.Trim())) accepted.Add(q);
                }

                if (accepted.Count < count)
                    _logger.LogInformation("Groq: {Accepted}/{Count} soru doğrulandı, eksik sorular için tekrar isteniyor.", accepted.Count, count);
            }

            return accepted.Count > 0 ? accepted : await new MockQuizGenerator().GenerateAsync(sectionText, count, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // HttpClient zaman aşımı da OperationCanceledException fırlatır; yalnızca gerçek iptal dışarı taşınır
            _logger.LogError(ex, "Groq soru üretimi sırasında istisna oluştu; sahte üreticiye geçiliyor.");
            return await new MockQuizGenerator().GenerateAsync(sectionText, count, ct);
        }
    }

    /// <summary>Tek bir üretim isteği yapar ve şema + dayanak kontrolünden geçen soruları döner. Servis hatasında null.</summary>
    private async Task<List<QuizQuestionGeneratedDto>?> RequestValidQuestionsAsync(
        string sectionText, int count, IReadOnlyCollection<string> alreadyAsked, CancellationToken ct)
    {
        var systemPrompt = @"Sen Türkçe ders notlarını analiz eden bir eğitim yapay zekasısın.
Sana verilen metne dayanarak çoktan seçmeli test soruları üret.
KURALLAR:
1. YALNIZCA verilen metindeki bilgilere dayan. Metinde olmayan hiçbir bilgi ekleme.
2. Her soru için tam 4 farklı seçenek oluştur.
3. Tek bir doğru cevap olsun ve seçenekler arasında 0-3 indeksini belirt.
4. Doğru cevabın metindeki dayanağını 'explanation' alanında açıkla.
5. Çıktıyı JSON formatında ver:
{
  ""questions"": [
    {
      ""questionText"": ""..."",
      ""options"": [""A"", ""B"", ""C"", ""D""],
      ""correctOptionIndex"": 0,
      ""explanation"": ""...""
    }
  ]
}";

        var userPrompt = $"Bölüm Metni:\n{sectionText}\n\nLütfen yukarıdaki metinden {count} adet çoktan seçmeli soru üret.";
        if (alreadyAsked.Count > 0)
            userPrompt += "\nŞu sorulardan farklı sorular üret:\n- " + string.Join("\n- ", alreadyAsked);

        var requestBody = new
        {
            model = _model,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            },
            response_format = new { type = "json_object" },
            temperature = 0.3
        };

        var jsonString = await PostWithRetryAsync(requestBody, ct);
        if (jsonString is null) return null;

        using var doc = JsonDocument.Parse(jsonString);
        var content = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        var valid = new List<QuizQuestionGeneratedDto>();
        if (string.IsNullOrWhiteSpace(content)) return valid;

        using var contentDoc = JsonDocument.Parse(content);
        if (!contentDoc.RootElement.TryGetProperty("questions", out var questionsArray) ||
            questionsArray.ValueKind != JsonValueKind.Array)
            return valid;

        foreach (var qEl in questionsArray.EnumerateArray())
        {
            // Eksik alanlı soru tüm yanıtı geçersiz kılmaz, yalnızca o soru elenir
            if (!qEl.TryGetProperty("questionText", out var textEl) ||
                !qEl.TryGetProperty("options", out var optsEl) || optsEl.ValueKind != JsonValueKind.Array ||
                !qEl.TryGetProperty("correctOptionIndex", out var idxEl) || !idxEl.TryGetInt32(out var corrIdx))
                continue;

            var qText = textEl.GetString() ?? "";
            var opts = optsEl.EnumerateArray().Select(o => o.ValueKind == JsonValueKind.String ? o.GetString() ?? "" : "").ToList();
            var exp = qEl.TryGetProperty("explanation", out var expEl) && expEl.ValueKind == JsonValueKind.String ? expEl.GetString() : null;

            var qDto = new QuizQuestionGeneratedDto(qText, opts, corrIdx, exp);
            if (_validator.ValidateQuestion(qDto, sectionText).IsValid)
                valid.Add(qDto);
        }

        return valid;
    }

    /// <summary>
    /// İsteği gönderir; 429 (kota) ve 5xx yanıtlarında üstel geri çekilmeyle en fazla MaxAttempts kez dener.
    /// Retry-After başlığı varsa (en fazla 10 sn) ona uyar. Başarısızlıkta null döner.
    /// </summary>
    private async Task<string?> PostWithRetryAsync(object requestBody, CancellationToken ct)
    {
        var delay = TimeSpan.FromSeconds(1);

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            using var response = await _http.PostAsJsonAsync(Endpoint, requestBody, ct);
            if (response.IsSuccessStatusCode)
                return await response.Content.ReadAsStringAsync(ct);

            var status = (int)response.StatusCode;
            var retryable = status == 429 || status >= 500;
            if (!retryable || attempt == MaxAttempts)
            {
                _logger.LogError("Groq API hatası: {StatusCode} (deneme {Attempt}/{Max})", response.StatusCode, attempt, MaxAttempts);
                return null;
            }

            var wait = response.Headers.RetryAfter?.Delta ?? delay;
            if (wait > MaxRetryDelay) wait = MaxRetryDelay;
            if (wait < TimeSpan.Zero) wait = TimeSpan.Zero;

            _logger.LogWarning("Groq {StatusCode} döndü; {Seconds} sn sonra yeniden denenecek (deneme {Attempt}/{Max}).",
                status, wait.TotalSeconds, attempt, MaxAttempts);

            await _delay(wait, ct);
            delay *= 2;
        }

        return null;
    }
}
