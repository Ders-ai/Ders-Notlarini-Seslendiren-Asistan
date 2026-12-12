using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

public class QuizService : IQuizService
{
    private readonly IQuizRepository _quizzes;
    private readonly IGenericRepository<QuizQuestion> _questions;
    private readonly IQuizAttemptRepository _attempts;
    private readonly IDocumentRepository _documents;
    private readonly IGenericRepository<DocumentSection> _sections;
    private readonly IQuizGenerator _quizGenerator;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<QuizService> _logger;
    private readonly IQuizGenerationQueue? _queue;
    private readonly ISharedContentAccess? _sharedAccess;
    private readonly INotificationService? _notifications;
    private readonly int _dailyLimit;

    public const int MaxDailyQuizzesPerUser = 10;

    /// <summary>Bu süreden uzun "Pending" kalan test (ör. sunucu yeniden başladı) başarısız sayılır.</summary>
    public static readonly TimeSpan PendingTimeout = TimeSpan.FromMinutes(5);

    public QuizService(
        IQuizRepository quizzes,
        IGenericRepository<QuizQuestion> questions,
        IQuizAttemptRepository attempts,
        IDocumentRepository documents,
        IGenericRepository<DocumentSection> sections,
        IQuizGenerator quizGenerator,
        IUnitOfWork uow,
        ILogger<QuizService> logger,
        IQuizGenerationQueue? queue = null,
        ISharedContentAccess? sharedAccess = null,
        INotificationService? notifications = null,
        IOptions<GroqOptions>? groqOptions = null)
    {
        // Günlük sınır ayardan (Groq:MaxDailyQuizzesPerUser) okunur; ayar yoksa 10
        _dailyLimit = groqOptions?.Value.MaxDailyQuizzesPerUser is > 0 and var limit ? limit : MaxDailyQuizzesPerUser;
        _quizzes = quizzes;
        _questions = questions;
        _attempts = attempts;
        _documents = documents;
        _sections = sections;
        _quizGenerator = quizGenerator;
        _uow = uow;
        _logger = logger;
        _queue = queue;
        _sharedAccess = sharedAccess;
        _notifications = notifications;
    }

    public async Task<QuizDetailDto> CreateQuizAsync(Guid userId, Guid documentId, CreateQuizRequest request, CancellationToken ct = default)
    {
        var doc = await _documents.GetByIdAsync(documentId, ct);
        if (doc is null || doc.OwnerId != userId)
            throw new NotFoundException("Belge bulunamadı.");

        // Kota kontrolü: Günlük test üretim sınırı (10 test)
        var todayCount = await _quizzes.GetDailyCountAsync(userId, DateTime.UtcNow, ct);
        if (todayCount >= _dailyLimit)
            throw new BusinessValidationException("Quota", $"Günlük test üretim sınırına ({_dailyLimit} test) ulaştınız. Lütfen yarın tekrar deneyin.");

        string defaultTitle;

        if (request.SectionId.HasValue)
        {
            var section = await _sections.Query()
                .FirstOrDefaultAsync(s => s.Id == request.SectionId.Value && s.DocumentId == documentId, ct);
            if (section is null)
                throw new NotFoundException("Bölüm bulunamadı.");

            defaultTitle = $"{section.Title} Testi";
        }
        else
        {
            defaultTitle = $"{doc.Title} Genel Testi";
        }

        var quiz = new Quiz
        {
            DocumentId = documentId,
            SectionId = request.SectionId,
            OwnerId = userId,
            Title = !string.IsNullOrWhiteSpace(request.Title) ? request.Title.Trim() : defaultTitle,
            Status = QuizStatus.Pending,
            Privacy = PrivacyLevel.Private
        };

        await _quizzes.AddAsync(quiz, ct);
        await _uow.SaveChangesAsync(ct);

        int questionCount = Math.Clamp(request.QuestionCount, 1, 15);

        if (_queue is not null)
        {
            // Asenkron üretim: istek hemen "Pending" durumuyla döner (202), istemci durumu GET ile izler
            await _queue.EnqueueAsync(new QuizGenerationJob(quiz.Id, questionCount), ct);
            return MapToDetailDto(quiz);
        }

        // Kuyruk yoksa (ör. birim testleri) aynı üretim adımı istek içinde çalıştırılır
        await GenerateQuestionsAsync(quiz.Id, questionCount, ct);
        return MapToDetailDto(quiz);
    }

    public async Task GenerateQuestionsAsync(Guid quizId, int questionCount, CancellationToken ct = default)
    {
        var quiz = await _quizzes.GetWithQuestionsAsync(quizId, ct);
        if (quiz is null || quiz.Status != QuizStatus.Pending)
            return;

        // Kimliği önceden atanmış yeni soruların "eklenecek" olarak izlenmesi için açıkça eklenir.
        // (Kayıtlı bir testin koleksiyonuna doğrudan eklenen kimlikli varlığı EF Core mevcut kayıt sanıp güncellemeye çalışır.)
        var newQuestions = new List<QuizQuestion>();

        try
        {
            string sectionText;
            if (quiz.SectionId.HasValue)
            {
                var section = await _sections.Query()
                    .FirstOrDefaultAsync(s => s.Id == quiz.SectionId.Value && s.DocumentId == quiz.DocumentId, ct);
                sectionText = section?.Content ?? string.Empty;
            }
            else
            {
                var sections = await _sections.Query()
                    .Where(s => s.DocumentId == quiz.DocumentId)
                    .OrderBy(s => s.OrderIndex)
                    .ToListAsync(ct);

                sectionText = string.Join("\n\n", sections.Select(s => s.Content).Where(c => !string.IsNullOrEmpty(c)));
            }

            var generated = await _quizGenerator.GenerateAsync(sectionText, Math.Clamp(questionCount, 1, 15), ct);
            if (generated.Count == 0)
                throw new InvalidOperationException("Metinden soru üretilemedi.");

            int order = 0;
            foreach (var g in generated)
            {
                // Seçenekleri rastgele karıştır (shuffle) ve yeni doğru indeksi hesapla
                var originalCorrect = g.Options[g.CorrectOptionIndex];
                var shuffledOptions = g.Options.OrderBy(_ => Random.Shared.Next()).ToList();
                var newCorrectIndex = shuffledOptions.IndexOf(originalCorrect);

                var question = new QuizQuestion
                {
                    QuizId = quiz.Id,
                    QuestionText = g.QuestionText,
                    OptionsJson = JsonSerializer.Serialize(shuffledOptions),
                    CorrectOptionIndex = newCorrectIndex,
                    Explanation = g.Explanation,
                    OrderIndex = order++
                };

                await _questions.AddAsync(question, ct);
                newQuestions.Add(question);
            }

            quiz.Status = QuizStatus.Ready;
            await _uow.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "Test oluşturulurken hata meydana geldi: {QuizId}", quiz.Id);
            // Kaydedilemeyen yeni sorular izlemeden çıkarılır; test soru olmadan "Failed" olarak kaydedilir
            foreach (var question in newQuestions)
            {
                _questions.Remove(question);
                quiz.Questions.Remove(question);
            }
            quiz.Status = QuizStatus.Failed;
            await _uow.SaveChangesAsync(ct);
        }

        await NotifyOwnerAsync(quiz, ct);
    }

    /// <summary>FG-7: Test hazır olduğunda (veya üretilemediğinde) sahibine bildirim; dokununca test ekranı açılır.</summary>
    private async Task NotifyOwnerAsync(Quiz quiz, CancellationToken ct)
    {
        if (_notifications is null) return;

        try
        {
            var ready = quiz.Status == QuizStatus.Ready;
            await _notifications.SendNotificationAsync(
                quiz.OwnerId,
                NotificationType.QuizReady,
                ready ? "Testin Hazır" : "Test Oluşturulamadı",
                ready
                    ? $"\"{quiz.Title}\" testi {quiz.Questions.Count} soruyla hazır."
                    : $"\"{quiz.Title}\" için soru üretilemedi. Lütfen daha sonra tekrar deneyin.",
                targetId: quiz.Id,
                ct: ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Test bildirimi gönderilemedi: {QuizId}", quiz.Id);
        }
    }

    public async Task<QuizDetailDto> GetQuizAsync(Guid userId, Guid quizId, CancellationToken ct = default)
    {
        var quiz = await _quizzes.GetWithQuestionsAsync(quizId, ct);
        if (quiz is null || !await CanViewQuizAsync(userId, quiz, ct))
            throw new NotFoundException("Test bulunamadı.");

        // Sunucu yeniden başladığında kuyrukta kalan test sonsuza dek "Pending" görünmesin
        if (quiz.Status == QuizStatus.Pending && quiz.CreatedAt < DateTime.UtcNow - PendingTimeout)
        {
            quiz.Status = QuizStatus.Failed;
            await _uow.SaveChangesAsync(ct);
        }

        return MapToDetailDto(quiz);
    }

    public async Task<QuizAttemptResultDto> SubmitAttemptAsync(
        Guid userId,
        Guid quizId,
        SubmitQuizAttemptRequest request,
        CancellationToken ct = default)
    {
        // Puanlama salt okunurdur: test ve sorular değişiklik izlenmeden okunur, yalnızca deneme kaydı eklenir
        var quiz = await _quizzes.GetWithQuestionsReadOnlyAsync(quizId, ct);
        if (quiz is null || !await CanViewQuizAsync(userId, quiz, ct))
            throw new NotFoundException("Test bulunamadı.");

        if (quiz.Status != QuizStatus.Ready)
            throw new BusinessValidationException("Quiz", "Test henüz hazır değil.");

        // Aynı soru iki kez gönderilirse son cevap geçerlidir (ToDictionary yinelenen anahtarda hata verirdi)
        var submissionDict = new Dictionary<Guid, int>();
        foreach (var a in request.Answers ?? [])
            submissionDict[a.QuestionId] = a.SelectedOptionIndex;

        int correctCount = 0;
        int totalCount = quiz.Questions.Count;
        var results = new List<QuestionResultDto>();

        foreach (var q in quiz.Questions.OrderBy(x => x.OrderIndex))
        {
            bool isAnswered = submissionDict.TryGetValue(q.Id, out var selectedIndex);
            bool isCorrect = isAnswered && selectedIndex == q.CorrectOptionIndex;

            if (isCorrect) correctCount++;

            results.Add(new QuestionResultDto(
                q.Id,
                isCorrect,
                q.CorrectOptionIndex,
                q.Explanation));
        }

        int score = totalCount > 0 ? (int)Math.Round((double)correctCount * 100 / totalCount) : 0;

        var attempt = new QuizAttempt
        {
            QuizId = quizId,
            UserId = userId,
            CorrectCount = correctCount,
            TotalQuestions = totalCount,
            CompletedAt = DateTime.UtcNow
        };

        await _attempts.AddAsync(attempt, ct);
        await _uow.SaveChangesAsync(ct);

        return new QuizAttemptResultDto(
            attempt.Id,
            correctCount,
            totalCount,
            score,
            results);
    }

    public async Task<IReadOnlyList<QuizListItemDto>> GetUserQuizzesAsync(Guid userId, CancellationToken ct = default) =>
        (await _quizzes.GetListByOwnerAsync(userId, ct))
            .Select(r => new QuizListItemDto(r.Id, r.DocumentId, r.Title, r.DocumentTitle, r.QuestionCount, r.Status,
                r.LastScore, r.Attempts, r.CreatedAt))
            .ToList();

    public async Task<QuizQuotaDto> GetQuotaAsync(Guid userId, CancellationToken ct = default)
    {
        var used = await _quizzes.GetDailyCountAsync(userId, DateTime.UtcNow, ct);
        return new QuizQuotaDto(used, _dailyLimit, Math.Max(0, _dailyLimit - used));
    }

    public async Task<IReadOnlyList<QuizAttemptHistoryDto>> GetAttemptsHistoryAsync(Guid userId, Guid quizId, CancellationToken ct = default)
    {
        var quiz = await _quizzes.GetByIdAsync(quizId, ct);
        if (quiz is null || !await CanViewQuizAsync(userId, quiz, ct))
            throw new NotFoundException("Test bulunamadı.");

        var history = await _attempts.GetHistoryByQuizAsync(quizId, userId, ct);

        return history.Select(h => new QuizAttemptHistoryDto(
            h.Id,
            h.QuizId,
            quiz.Title,
            h.CorrectCount,
            h.TotalQuestions,
            h.TotalQuestions > 0 ? (int)Math.Round((double)h.CorrectCount * 100 / h.TotalQuestions) : 0,
            h.CompletedAt)).ToList();
    }

    /// <summary>FG-7: Sahibi dışında, testi paylaşım kurallarına göre görebilen kullanıcılar da çözebilir.</summary>
    private async Task<bool> CanViewQuizAsync(Guid userId, Quiz quiz, CancellationToken ct) =>
        quiz.OwnerId == userId ||
        (_sharedAccess is not null &&
         await _sharedAccess.CanViewAsync(userId, SharedContentType.Quiz, quiz.Id, quiz.OwnerId, ct));

    private static QuizDetailDto MapToDetailDto(Quiz quiz)
    {
        // GÜVENLİK: İstemciye dönen soru listesinde CorrectOptionIndex ve Explanation ASLA yer almaz!
        var questions = quiz.Questions
            .OrderBy(q => q.OrderIndex)
            .Select(q =>
            {
                var options = JsonSerializer.Deserialize<List<string>>(q.OptionsJson) ?? new List<string>();
                return new QuizQuestionDto(q.Id, q.QuestionText, options, q.OrderIndex);
            })
            .ToList();

        return new QuizDetailDto(
            quiz.Id,
            quiz.DocumentId,
            quiz.SectionId,
            quiz.Title,
            quiz.Status,
            quiz.Privacy,
            quiz.CreatedAt,
            questions);
    }
}
