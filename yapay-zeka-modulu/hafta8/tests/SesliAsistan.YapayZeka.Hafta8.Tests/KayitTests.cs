using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta7.Ses;
using SesliAsistan.YapayZeka.Hafta8.Cevrimdisi;
using SesliAsistan.YapayZeka.Hafta8.Kartlar;
using SesliAsistan.YapayZeka.Hafta8.Ozet;
using SesliAsistan.YapayZeka.Hafta8.Vurgulama;

namespace SesliAsistan.YapayZeka.Hafta8.Tests;

public class KayitTests
{
    [Fact]
    public void AddYapayZekaHafta8_ServisleriYeniSurumlerleDegistirir()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        // Uygulamanın kendi kayıtlarının aynısı
        services.AddSingleton<ITextRankSummarizer, TextRankSummarizer>();
        services.AddSingleton<IKeyTermExtractor, KeyTermExtractor>();
        services.AddSingleton<IDefinitionMatcher, DefinitionMatcher>();
        services.AddSingleton<IQuizValidator, QuizValidator>();
        services.AddSingleton<IFileStorage>(new BellekDepo());
        services.Configure<SesliAsistan.Business.Options.TtsOptions>(_ => { });
        services.Configure<SesliAsistan.Business.Options.GroqOptions>(_ => { });
        services.AddHttpClient<ITtsProvider, AzureSpeechTtsProvider>();
        services.AddHttpClient<IQuizGenerator, GroqQuizGenerator>();

        services.AddYapayZekaYedekleri(config);
        services.AddYapayZekaHafta7(config);
        services.AddYapayZekaHafta8(config);
        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        sp.GetRequiredService<IKeyTermExtractor>().Should().BeOfType<TerimFiltresi>();
        sp.GetRequiredService<IDefinitionMatcher>().Should().BeOfType<GenisTanimEslestirici>();
        sp.GetRequiredService<IKartGuvenDegerlendirici>().Should().BeOfType<GenisKartGuvenDegerlendirici>();
        sp.GetRequiredService<ITextRankSummarizer>().Should().BeOfType<KonumAgirlikliOzetleyici>();
        sp.GetRequiredService<IParcaliSesServisi>().Should().BeOfType<VurgulamaliParcaliSesServisi>();
        sp.GetRequiredService<IParcaliSesServisi>().Should().BeSameAs(sp.GetRequiredService<ICumleZamanlamaDeposu>());
        sp.GetRequiredService<IIndirmePaketiServisi>().Should().NotBeNull();
        sp.GetRequiredService<IZamanlamaliTts>().Should().BeOfType<YedekliZamanlamaliTts>();
        sp.GetServices<ITextRankSummarizer>().Should().ContainSingle();
        sp.GetServices<IParcaliSesServisi>().Should().ContainSingle();
    }
}
