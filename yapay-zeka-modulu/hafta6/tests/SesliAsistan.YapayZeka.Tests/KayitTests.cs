using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SesliAsistan.Business;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Tests;

public class KayitTests
{
    [Fact]
    public void AddYapayZekaYedekleri_MevcutKayitlariYedekliSurumlerleDegistirir()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Piper:Enabled"] = "true",
            ["Piper:ModelPath"] = "tr.onnx",
            ["Ollama:Enabled"] = "true"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IQuizValidator, QuizValidator>();
        services.Configure<SesliAsistan.Business.Options.TtsOptions>(_ => { });
        services.Configure<SesliAsistan.Business.Options.GroqOptions>(_ => { });
        // Kerim'in kaydındaki iki satırın aynısı
        services.AddHttpClient<ITtsProvider, AzureSpeechTtsProvider>();
        services.AddHttpClient<IQuizGenerator, GroqQuizGenerator>();

        services.AddYapayZekaYedekleri(config);
        using var sp = services.BuildServiceProvider();

        sp.GetRequiredService<ITtsProvider>().Should().BeOfType<YedekliTtsProvider>();
        sp.GetRequiredService<IQuizGenerator>().Should().BeOfType<YedekliSoruUretici>();
        sp.GetServices<ITtsProvider>().Should().ContainSingle();
        sp.GetServices<IQuizGenerator>().Should().ContainSingle();
    }
}
