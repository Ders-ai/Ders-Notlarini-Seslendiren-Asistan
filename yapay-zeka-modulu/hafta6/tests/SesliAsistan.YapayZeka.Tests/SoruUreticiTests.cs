using System.Net;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Tests;

public class SoruUreticiTests
{
    private const string Metin =
        "Fotosentez, bitkilerin güneş ışığını kullanarak karbondioksit ve sudan glikoz üretmesidir. " +
        "Fotosentez kloroplast organelinde gerçekleşir. Klorofil pigmenti ışığı soğurur.";

    private static string Soru(string soru, params string[] secenekler) =>
        $$"""{"questionText":"{{soru}}","options":[{{string.Join(",", secenekler.Select(s => $"\"{s}\""))}}],"correctOptionIndex":0,"explanation":"Metinde fotosentez kloroplastta gerçekleşir denir."}""";

    private static string Paket(params string[] sorular) => $$"""{"questions":[{{string.Join(",", sorular)}}]}""";

    private static readonly string TurkceSoru = Soru("Fotosentez hangi organelde gerçekleşir?", "Kloroplast", "Mitokondri", "Ribozom", "Çekirdek");
    private static readonly string IngilizceSoru = Soru("Which organelle does photosynthesis occur in?", "Chloroplast", "Mitochondria", "Ribosome", "Nucleus");

    private static string OllamaYaniti(string icerik) =>
        System.Text.Json.JsonSerializer.Serialize(new { message = new { role = "assistant", content = icerik }, done = true });

    private static string GroqYaniti(string icerik) =>
        System.Text.Json.JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = icerik } } } });

    private static OllamaSoruUretici Ollama(SahteHttp h, bool etkin = true) =>
        new(new HttpClient(h), new QuizValidator(), Options.Create(new OllamaOptions { Enabled = etkin }),
            NullLogger<OllamaSoruUretici>.Instance);

    private static KatiGroqSoruUretici Groq(SahteHttp h, string anahtar = "test-anahtar") =>
        new(new HttpClient(h), new QuizValidator(), Options.Create(new GroqOptions { ApiKey = anahtar, Model = "m" }),
            NullLogger<KatiGroqSoruUretici>.Instance);

    [Theory]
    [InlineData("Which of the following is true about the text?", true)]
    [InlineData("What is the main idea of the text?", true)]
    [InlineData("Fotosentez hangi organelde gerçekleşir?", false)]
    [InlineData("Aşağıdakilerden hangisi doğrudur?", false)]
    [InlineData("Klorofil ne işe yarar?", false)]
    public void IngilizceSezgisi(string metin, bool beklenen)
        => SoruJson.IngilizceGorunuyor(metin).Should().Be(beklenen);

    [Fact]
    public async Task Ollama_GecerliTurkceSoruyuDondururIngilizceyiEler()
    {
        var h = SahteHttp.Json(OllamaYaniti(Paket(TurkceSoru, IngilizceSoru)));
        var sonuc = await Ollama(h).GenerateAsync(Metin, 2);
        sonuc.Should().ContainSingle().Which.QuestionText.Should().Contain("Fotosentez");
        h.Govdeler.Single().Should().Contain("\"format\":\"json\"").And.Contain("\"stream\":false");
    }

    [Fact]
    public async Task Ollama_BozukJsonda_BosListeDoner()
    {
        var h = SahteHttp.Json(OllamaYaniti("Tabii! İşte sorular: {questions: [bozuk"));
        (await Ollama(h).GenerateAsync(Metin, 3)).Should().BeEmpty();
    }

    [Fact]
    public async Task Ollama_KodBlokluCevabiDaCozer()
    {
        var h = SahteHttp.Json(OllamaYaniti("```json\n" + Paket(TurkceSoru) + "\n```"));
        (await Ollama(h).GenerateAsync(Metin, 1)).Should().HaveCount(1);
    }

    [Fact]
    public async Task Ollama_SunucuYoksa_KullanilamazHatasiAtar()
    {
        var h = new SahteHttp(_ => throw new HttpRequestException("bağlantı reddedildi"));
        await FluentActions.Awaiting(() => Ollama(h).GenerateAsync(Metin, 1))
            .Should().ThrowAsync<SaglayiciKullanilamazException>();
    }

    [Fact]
    public async Task Groq_429_KotaHatasiOlarakAtilir()
    {
        var h = SahteHttp.Json("{}", HttpStatusCode.TooManyRequests);
        var ex = await FluentActions.Awaiting(() => Groq(h).GenerateAsync(Metin, 1))
            .Should().ThrowAsync<SaglayiciKullanilamazException>();
        ex.Which.KotaDoldu.Should().BeTrue();
    }

    [Fact]
    public async Task Groq_AnahtarYoksa_SahteSoruDegilHataDoner()
    {
        var h = SahteHttp.Json(GroqYaniti(Paket(TurkceSoru)));
        await FluentActions.Awaiting(() => Groq(h, anahtar: "").GenerateAsync(Metin, 1))
            .Should().ThrowAsync<SaglayiciKullanilamazException>();
        h.Govdeler.Should().BeEmpty();
    }

    [Fact]
    public async Task Groq_BasariliYanitiCozer()
    {
        var h = SahteHttp.Json(GroqYaniti(Paket(TurkceSoru)));
        (await Groq(h).GenerateAsync(Metin, 1)).Should().ContainSingle();
    }

    // ------------------------------------------------ zincir

    private sealed class SahteSaglayici : IHaricTutabilenSoruUretici
    {
        private readonly Queue<Func<IReadOnlyList<QuizQuestionGeneratedDto>>> _yanitlar;
        public SahteSaglayici(string ad, params Func<IReadOnlyList<QuizQuestionGeneratedDto>>[] yanitlar)
        { Ad = ad; _yanitlar = new(yanitlar); }
        public string Ad { get; }
        public int Cagri { get; private set; }
        public List<IReadOnlyCollection<string>?> Haricler { get; } = new();
        public Task<IReadOnlyList<QuizQuestionGeneratedDto>> UretAsync(string metin, int adet, IReadOnlyCollection<string>? haricTut, CancellationToken ct)
        {
            Cagri++;
            Haricler.Add(haricTut);
            return Task.FromResult(_yanitlar.Count > 0 ? _yanitlar.Dequeue()() : Array.Empty<QuizQuestionGeneratedDto>());
        }
    }

    private static QuizQuestionGeneratedDto Q(string s) => new(s, new() { "a", "b", "c", "d" }, 0, null);
    private static IReadOnlyList<QuizQuestionGeneratedDto> L(params string[] s) => s.Select(Q).ToList();
    private static Func<IReadOnlyList<QuizQuestionGeneratedDto>> Kota(string ad) => () => throw new SaglayiciKullanilamazException(ad, "429", true);

    private static YedekliSoruUretici Zincir(params IHaricTutabilenSoruUretici[] z) =>
        new(z, new MockQuizGenerator(), 2, NullLogger.Instance);

    [Fact]
    public async Task Zincir_BirincilBasariliysa_YedekCagrilmaz()
    {
        var groq = new SahteSaglayici("Groq", () => L("s1", "s2"));
        var ollama = new SahteSaglayici("Ollama", () => L("o1", "o2"));
        var z = Zincir(groq, ollama);
        (await z.GenerateAsync(Metin, 2)).Select(q => q.QuestionText).Should().Equal("s1", "s2");
        ollama.Cagri.Should().Be(0);
        z.SonKullanilanSaglayici.Should().Be("Groq");
    }

    [Fact]
    public async Task Zincir_Groq429_OllamayaGecer()
    {
        var groq = new SahteSaglayici("Groq", Kota("Groq"));
        var ollama = new SahteSaglayici("Ollama", () => L("o1", "o2"));
        var z = Zincir(groq, ollama);
        (await z.GenerateAsync(Metin, 2)).Should().HaveCount(2);
        z.SonKullanilanSaglayici.Should().Be("Ollama");
    }

    [Fact]
    public async Task Zincir_EksikSorulariAyniSaglayicidanFarkliOlarakIster()
    {
        var groq = new SahteSaglayici("Groq", () => L("s1"), () => L("s1", "s2"), () => L("s3"));
        var z = Zincir(groq);
        (await z.GenerateAsync(Metin, 3)).Select(q => q.QuestionText).Should().Equal("s1", "s2", "s3");
        groq.Cagri.Should().Be(3);
        groq.Haricler[1].Should().BeEquivalentTo(new[] { "s1" });
    }

    [Fact]
    public async Task Zincir_YenidenDenemeSiniriniAsmaz()
    {
        var groq = new SahteSaglayici("Groq", () => L("s1"), () => L("s1"), () => L("s1"), () => L("s2"));
        (await Zincir(groq).GenerateAsync(Metin, 3)).Should().HaveCount(1);
        groq.Cagri.Should().Be(3); // ilk istek + 2 yeniden deneme
    }

    [Fact]
    public async Task Zincir_HicbiriCalismazsa_MockaDuser()
    {
        var z = Zincir(new SahteSaglayici("Groq", Kota("Groq")), new SahteSaglayici("Ollama", Kota("Ollama")));
        (await z.GenerateAsync(Metin, 2)).Should().NotBeEmpty();
        z.SonKullanilanSaglayici.Should().Be("Mock");
    }

    [Fact]
    public async Task Zincir_KismiSonucuSahteSorularlaKaristirmaz()
    {
        var groq = new SahteSaglayici("Groq", () => L("s1"), Kota("Groq"));
        var ollama = new SahteSaglayici("Ollama", () => L("o1", "o2", "o3"));
        var z = Zincir(groq, ollama);
        (await z.GenerateAsync(Metin, 3)).Select(q => q.QuestionText).Should().Equal("s1");
        z.SonKullanilanSaglayici.Should().Be("Groq");
    }
}
