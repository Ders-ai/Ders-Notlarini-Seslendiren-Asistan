using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Services;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Tests;

/// <summary>FG-6: Asenkron test üretimi (kuyruk), bekleyen testin zaman aşımı ve Groq yeniden deneme davranışı.</summary>
public class QuizGenerationTests
{
    private class RecordingQueue : IQuizGenerationQueue
    {
        public List<QuizGenerationJob> Jobs { get; } = new();

        public ValueTask EnqueueAsync(QuizGenerationJob job, CancellationToken ct = default)
        {
            Jobs.Add(job);
            return ValueTask.CompletedTask;
        }

        public async IAsyncEnumerable<QuizGenerationJob> DequeueAllAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct)
        {
            foreach (var job in Jobs) yield return job;
            await Task.CompletedTask;
        }
    }

    private static QuizService CreateService(AppDbContext db, IQuizGenerationQueue? queue) =>
        new(
            new QuizRepository(db),
            new GenericRepository<QuizQuestion>(db),
            new QuizAttemptRepository(db),
            new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db),
            new MockQuizGenerator(),
            new UnitOfWork(db),
            NullLogger<QuizService>.Instance,
            queue);

    private static async Task<(User User, Document Doc, DocumentSection Section)> SeedAsync(AppDbContext db)
    {
        var user = new User { Email = "kuyruk@uni.edu.tr", FullName = "Kuyruk", PasswordHash = "h" };
        var doc = new Document { Title = "Veritabanı", OriginalFileName = "db.pdf", StoragePath = "p", Owner = user };
        var section = new DocumentSection
        {
            Document = doc, Title = "Anahtarlar",
            Content = "Birincil anahtar her satırı tekil olarak tanımlar. Yabancı anahtar tablolar arası ilişki kurar."
        };
        await db.Users.AddAsync(user);
        await db.DocumentSections.AddAsync(section);
        await db.SaveChangesAsync();
        return (user, doc, section);
    }

    [Fact]
    public async Task CreateQuiz_KuyrukVarken_HemenPendingDonerVeIsKuyrugaEklenir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await SeedAsync(db);
        var queue = new RecordingQueue();
        var service = CreateService(db, queue);

        var result = await service.CreateQuizAsync(user.Id, doc.Id, new CreateQuizRequest(section.Id, 4));

        result.Status.Should().Be(QuizStatus.Pending);
        result.Questions.Should().BeEmpty();
        queue.Jobs.Should().ContainSingle().Which.Should().Be(new QuizGenerationJob(result.Id, 4));

        // Arka plan işleyicisinin yaptığı adım
        await service.GenerateQuestionsAsync(result.Id, 4);

        var ready = await service.GetQuizAsync(user.Id, result.Id);
        ready.Status.Should().Be(QuizStatus.Ready);
        ready.Questions.Should().NotBeEmpty();
    }

    [Fact]
    public async Task GenerateQuestions_HazirTestIcinTekrarCagrilirsa_SorulariCogaltmaz()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await SeedAsync(db);
        var service = CreateService(db, queue: null);

        var result = await service.CreateQuizAsync(user.Id, doc.Id, new CreateQuizRequest(section.Id, 2));
        var before = await db.QuizQuestions.CountAsync();

        await service.GenerateQuestionsAsync(result.Id, 2);

        (await db.QuizQuestions.CountAsync()).Should().Be(before);
    }

    [Fact]
    public async Task GetQuiz_UzunSuredirPendingKalanTest_FailedOlarakIsaretlenir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, _) = await SeedAsync(db);
        var quiz = new Quiz { Document = doc, Owner = user, Title = "Takılı Test", Status = QuizStatus.Pending };
        await db.Quizzes.AddAsync(quiz);
        await db.SaveChangesAsync();

        // Oluşturulma zamanı zaman aşımından daha eskiye çekilir
        quiz.CreatedAt = DateTime.UtcNow - QuizService.PendingTimeout - TimeSpan.FromMinutes(1);
        await db.SaveChangesAsync();

        var detail = await CreateService(db, queue: null).GetQuizAsync(user.Id, quiz.Id);

        detail.Status.Should().Be(QuizStatus.Failed);
    }

    // ---- Groq: 429 yeniden deneme ve eksik soruların tamamlanması ----

    private const string Source =
        "Birincil anahtar her satırı tekil olarak tanımlar. Yabancı anahtar tablolar arası ilişki kurar.";

    private static object Question(string text, string correct) => new
    {
        questionText = text,
        options = new[] { correct, "Veri sıkıştırma yapar", "Ağ bağlantısını yönetir", "Kullanıcı arayüzü çizer" },
        correctOptionIndex = 0,
        explanation = "Metinde açıkça belirtilmiştir."
    };

    private static HttpResponseMessage GroqOk(params object[] questions)
    {
        var content = JsonSerializer.Serialize(new { questions });
        var body = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content } } } });
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }

    private class SequenceHandler : HttpMessageHandler
    {
        private readonly Queue<Func<HttpResponseMessage>> _responses;
        public int Calls { get; private set; }

        public SequenceHandler(params Func<HttpResponseMessage>[] responses) => _responses = new(responses);

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            var next = _responses.Count > 1 ? _responses.Dequeue() : _responses.Peek();
            return Task.FromResult(next());
        }
    }

    private static (GroqQuizGenerator Generator, List<TimeSpan> Delays) CreateGroq(SequenceHandler handler)
    {
        var http = new HttpClient(handler);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "test-anahtari");
        var delays = new List<TimeSpan>();
        var generator = new GroqQuizGenerator(http, new QuizValidator(), NullLogger<GroqQuizGenerator>.Instance,
            (d, _) => { delays.Add(d); return Task.CompletedTask; });
        return (generator, delays);
    }

    [Fact]
    public async Task Groq_429SonrasiBasarili_UstelGeriCekilmeyleYenidenDener()
    {
        var handler = new SequenceHandler(
            () => new HttpResponseMessage(HttpStatusCode.TooManyRequests),
            () => GroqOk(
                Question("Birincil anahtar ne işe yarar?", "Her satırı tekil olarak tanımlar"),
                Question("Yabancı anahtar ne sağlar?", "Tablolar arası ilişki kurar")));
        var (groq, delays) = CreateGroq(handler);

        var questions = await groq.GenerateAsync(Source, 2);

        handler.Calls.Should().Be(2);
        delays.Should().Equal(TimeSpan.FromSeconds(1));
        questions.Should().HaveCount(2);
        questions.Select(q => q.Explanation).Should().OnlyContain(e => e == "Metinde açıkça belirtilmiştir.");
    }

    [Fact]
    public async Task Groq_EksikSoruGelirse_EksikKadarTekrarIster()
    {
        var handler = new SequenceHandler(
            () => GroqOk(Question("Birincil anahtar ne işe yarar?", "Her satırı tekil olarak tanımlar")),
            () => GroqOk(Question("Yabancı anahtar ne sağlar?", "Tablolar arası ilişki kurar")));
        var (groq, _) = CreateGroq(handler);

        var questions = await groq.GenerateAsync(Source, 2);

        handler.Calls.Should().Be(2);
        questions.Select(q => q.QuestionText).Should()
            .Equal("Birincil anahtar ne işe yarar?", "Yabancı anahtar ne sağlar?");
    }

    [Fact]
    public async Task Groq_SurekliKotaHatasi_UcDenemedenSonraYedekUreticiyeGecer()
    {
        var handler = new SequenceHandler(() => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var (groq, delays) = CreateGroq(handler);

        var questions = await groq.GenerateAsync(Source, 2);

        handler.Calls.Should().Be(GroqQuizGenerator.MaxAttempts);
        delays.Should().Equal(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2));
        questions.Should().NotBeEmpty(); // yerel sahte üretici
    }
}
