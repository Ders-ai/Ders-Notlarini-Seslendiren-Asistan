using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SesliAsistan.API.YapayZeka;
using SesliAsistan.Business;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Services;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;
using SesliAsistan.YapayZeka.Hafta9.Ozet;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.Tests;

/// <summary>
/// Yapay zekâ modüllerinin (Hafta 6-9) uygulamaya bağlanması ve kapatılan Groq modelinin değiştirilmesi.
/// </summary>
public class YapayZekaEntegrasyonTests
{
    // ---- Groq modeli ----

    [Fact]
    public void GroqOptions_VarsayilanModel_KapatilanLlamaDegil()
    {
        new GroqOptions().Model.Should().Be("openai/gpt-oss-120b");

        var ayarlar = JsonDocument.Parse(File.ReadAllText(AyarDosyasi()));
        ayarlar.RootElement.GetProperty("Groq").GetProperty("Model").GetString().Should().Be(GroqOptions.DefaultModel);
    }

    [Fact]
    public async Task GroqQuizGenerator_AyardakiModeliGonderir()
    {
        var handler = new YakalayanHandler();
        var http = new HttpClient(handler);
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "anahtar");
        var generator = new GroqQuizGenerator(http, new QuizValidator(), NullLogger<GroqQuizGenerator>.Instance,
            Options.Create(new GroqOptions { ApiKey = "anahtar", Model = "openai/gpt-oss-20b" }));

        await generator.GenerateAsync("Birincil anahtar her satırı tekil olarak tanımlar.", 1);

        handler.Govdeler.Should().NotBeEmpty();
        handler.Govdeler.Should().OnlyContain(g => g.Contains("\"model\":\"openai/gpt-oss-20b\""));
    }

    [Fact]
    public async Task GroqQuizGenerator_AyarYoksa_VarsayilanModeliGonderir()
    {
        var handler = new YakalayanHandler();
        var http = new HttpClient(handler);
        http.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", "anahtar");
        var generator = new GroqQuizGenerator(http, new QuizValidator(), NullLogger<GroqQuizGenerator>.Instance);

        await generator.GenerateAsync("Birincil anahtar her satırı tekil olarak tanımlar.", 1);

        handler.Govdeler.Should().OnlyContain(g => g.Contains("\"model\":\"openai/gpt-oss-120b\"") && !g.Contains("llama"));
    }

    // ---- Servis kayıtları ----

    [Fact]
    public void ApiKayitlari_YapayZekaModullerineCozulur()
    {
        using var sp = ApiServisleri();
        using var scope = sp.CreateScope();
        var s = scope.ServiceProvider;

        s.GetRequiredService<IQuizGenerator>().Should().BeOfType<YedekliSoruUretici>();
        s.GetRequiredService<ITtsProvider>().Should().BeOfType<YedekliTtsProvider>();
        s.GetRequiredService<ITextRankSummarizer>().Should().BeOfType<ParagrafAgirlikliOzetleyici>();
        s.GetRequiredService<ITitleAwareSummarizer>().Should().BeOfType<BaslikliOzetleyiciAdaptoru>();
        s.GetRequiredService<IFlashcardContentGenerator>().Should().BeOfType<KaynakliKartUreticiAdaptoru>();
        s.GetRequiredService<IKeyTermExtractor>().GetType().Namespace.Should().StartWith("SesliAsistan.YapayZeka");
        s.GetRequiredService<IDefinitionMatcher>().GetType().Namespace.Should().StartWith("SesliAsistan.YapayZeka");
        s.GetRequiredService<IFlashcardService>().Should().NotBeNull();
        s.GetRequiredService<ISummaryService>().Should().NotBeNull();
    }

    [Fact]
    public async Task ApiKayitlari_GroqAnahtariYokken_KartlarKuralTabanliUretilir()
    {
        using var sp = ApiServisleri();
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var (user, doc, section) = await Hafta7Tests.SeedAsync(db,
            "Normalizasyon, veri tekrarını azaltma sürecidir. Birincil anahtar her satırı tekil olarak tanımlar.");

        var deck = await scope.ServiceProvider.GetRequiredService<IFlashcardService>()
            .CreateFromSectionAsync(user.Id, doc.Id, section.Id, null);

        deck.Cards.Should().NotBeEmpty();
        deck.Cards.Should().OnlyContain(c => !string.IsNullOrWhiteSpace(c.Front) && !string.IsNullOrWhiteSpace(c.Back));
    }

    // ---- Bilgi kartı üreticisi ----

    [Fact]
    public async Task FlashcardService_UreticiKartDonerse_OnlariKullanir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await Hafta7Tests.SeedAsync(db, "Normalizasyon veri tekrarını azaltma sürecidir.");
        var uretici = new SahteKartUretici(
            new GeneratedFlashcard("Normalizasyon nedir?", "Veri tekrarını azaltma süreci.\n\nKaynak: “…”", false),
            new GeneratedFlashcard("Kural tabanlı kart", "Kavramın geçtiği cümle.", true));
        var service = KartServisi(db, uretici);

        var deck = await service.CreateFromSectionAsync(user.Id, doc.Id, section.Id, null);

        deck.Cards.Select(c => c.Front).Should().Equal("Normalizasyon nedir?", "Kural tabanlı kart");
        deck.Cards.Select(c => c.NeedsReview).Should().Equal(false, true);
        uretici.Istenen.Should().Be((doc.Id, section.Id, FlashcardService.GeneratedCardCount));
    }

    [Fact]
    public async Task FlashcardService_UreticiHataVerirse_KuralTabanliKartUretir()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await Hafta7Tests.SeedAsync(db, "Normalizasyon: veri tekrarını azaltma sürecidir.");
        var service = KartServisi(db, new SahteKartUretici { Hata = new InvalidOperationException("Groq yok") });

        var deck = await service.CreateFromSectionAsync(user.Id, doc.Id, section.Id, null);

        deck.Cards.Should().NotBeEmpty();
        deck.Cards.Should().Contain(c => c.Front.Contains("Normalizasyon", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task KaynakliKartUreticiAdaptoru_SonucuKartlaraCevirir()
    {
        var servis = new SahteKaynakliServis(new KartUretimSonucu(
            [new KaynakliKart("Ön", "Arka", "Alıntı", false, 0), new KaynakliKart("Ön 2", "Arka 2", null, true, 1)],
            KartUretimKaynagi.GenAI, []));
        var adaptor = new KaynakliKartUreticiAdaptoru(servis);

        var kartlar = await adaptor.GenerateAsync(Guid.NewGuid(), Guid.NewGuid(), 50);

        kartlar.Should().Equal(new GeneratedFlashcard("Ön", "Arka", false), new GeneratedFlashcard("Ön 2", "Arka 2", true));
        servis.IstenenAdet.Should().Be(KaynakliKartUretimServisi.EnFazlaKart);
    }

    // ---- Başlıklı özet ----

    [Fact]
    public async Task SummaryService_BaslikliOzetleyiciVarsa_BolumBasligiylaOzetler()
    {
        using var db = TestHelpers.CreateDb();
        var (user, doc, section) = await Hafta7Tests.SeedAsync(db, "Birinci cümle. İkinci cümle. Üçüncü cümle.");
        var ozetleyici = new SahteBaslikliOzetleyici();
        var service = new SummaryService(new SummaryRepository(db), new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db), new TextRankSummarizer(), new UnitOfWork(db),
            NullLogger<SummaryService>.Instance, titleAwareSummarizer: ozetleyici);

        var summary = await service.CreateSummaryAsync(user.Id, doc.Id, section.Id, SummaryLength.Short);

        ozetleyici.Baslik.Should().Be("Bölüm");
        summary.Content.Should().Be("Başlıklı özet.");
    }

    // ---- Yardımcılar ----

    internal static string AyarDosyasi()
    {
        var dizin = new DirectoryInfo(AppContext.BaseDirectory);
        while (dizin is not null && !File.Exists(Path.Combine(dizin.FullName, "SesliAsistan.sln")))
            dizin = dizin.Parent;
        return Path.Combine(dizin!.FullName, "src", "SesliAsistan.API", "appsettings.json");
    }

    internal static ServiceProvider ApiServisleri(Action<IServiceCollection>? ek = null)
    {
        var config = new ConfigurationBuilder()
            .AddJsonFile(AyarDosyasi())
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Secret"] = new string('x', 64),
                ["Kota:DosyaYolu"] = Path.Combine(Path.GetTempPath(), $"kota-{Guid.NewGuid():N}.json")
            })
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddDataAccess(config);
        // Testte PostgreSQL yerine bellek içi veritabanı
        services.RemoveAll<AppDbContext>();
        services.RemoveAll<DbContextOptions<AppDbContext>>();
        services.RemoveAll<Microsoft.EntityFrameworkCore.Infrastructure.IDbContextOptionsConfiguration<AppDbContext>>();
        var dbAdi = Guid.NewGuid().ToString();
        // AddDbContextPool'un havuz kayıtları da kaldırılır (bellek içi veritabanı havuzsuz kullanılır)
        foreach (var havuz in services.Where(d => d.ServiceType.IsGenericType &&
                     d.ServiceType.GetGenericArguments()[0] == typeof(AppDbContext) &&
                     (d.ServiceType.Name.Contains("DbContextPool") || d.ServiceType.Name.Contains("ScopedDbContextLease"))).ToList())
            services.Remove(havuz);
        services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(dbAdi));
        services.AddDistributedMemoryCache(); // API'de AddAppCaching ile eklenir
        services.AddBusiness(config);
        services.AddYapayZekaModulleri(config);
        ek?.Invoke(services);
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private static FlashcardService KartServisi(AppDbContext db, IFlashcardContentGenerator uretici) =>
        new(new FlashcardDeckRepository(db),
            new GenericRepository<Flashcard>(db),
            new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db),
            new KeyTermExtractor(),
            new DefinitionMatcher(),
            TestHelpers.CreateTtsService(db),
            new UnitOfWork(db),
            NullLogger<FlashcardService>.Instance,
            contentGenerator: uretici);

    private sealed class YakalayanHandler : HttpMessageHandler
    {
        public List<string> Govdeler { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Govdeler.Add(await request.Content!.ReadAsStringAsync(ct));
            const string bos = "{\"choices\":[{\"message\":{\"content\":\"{\\\"questions\\\":[]}\"}}]}";
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(bos, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class SahteKartUretici(params GeneratedFlashcard[] kartlar) : IFlashcardContentGenerator
    {
        public Exception? Hata { get; init; }
        public (Guid, Guid, int)? Istenen { get; private set; }

        public Task<IReadOnlyList<GeneratedFlashcard>> GenerateAsync(Guid documentId, Guid sectionId, int count, CancellationToken ct = default)
        {
            Istenen = (documentId, sectionId, count);
            if (Hata is not null) throw Hata;
            return Task.FromResult<IReadOnlyList<GeneratedFlashcard>>(kartlar);
        }
    }

    private sealed class SahteKaynakliServis(KartUretimSonucu sonuc) : IKaynakliKartUretimServisi
    {
        public int IstenenAdet { get; private set; }

        public Task<KartUretimSonucu> UretAsync(Guid belgeId, Guid bolumId, int adet = 10, CancellationToken ct = default)
        {
            IstenenAdet = adet;
            return Task.FromResult(sonuc);
        }
    }

    private sealed class SahteBaslikliOzetleyici : ITitleAwareSummarizer
    {
        public string? Baslik { get; private set; }

        public string Summarize(string text, string? title, SummaryLength length)
        {
            Baslik = title;
            return "Başlıklı özet.";
        }
    }
}
