using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Hafta7.Ses;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta7.Tests;

public class KayitTests
{
    [Fact]
    public void AddYapayZekaHafta7_TumServisleriKaydeder()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Kota:AzureKarakter:Sinir"] = "1234"
        }).Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IQuizValidator, QuizValidator>();
        services.AddSingleton<IKeyTermExtractor, KeyTermExtractor>();
        services.AddSingleton<IDefinitionMatcher, DefinitionMatcher>();
        services.AddSingleton<IFileStorage>(new Moq.Mock<IFileStorage>().Object);
        services.Configure<SesliAsistan.Business.Options.TtsOptions>(_ => { });
        services.Configure<SesliAsistan.Business.Options.GroqOptions>(_ => { });
        services.AddHttpClient<ITtsProvider, AzureSpeechTtsProvider>();
        services.AddHttpClient<IQuizGenerator, GroqQuizGenerator>();

        services.AddYapayZekaYedekleri(config);
        services.AddYapayZekaHafta7(config);
        using var sp = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });

        sp.GetRequiredService<ITtsProvider>().Should().BeOfType<YedekliTtsProvider>();
        sp.GetRequiredService<IQuizGenerator>().Should().BeOfType<YedekliSoruUretici>();
        sp.GetServices<ITtsProvider>().Should().ContainSingle();
        sp.GetServices<IQuizGenerator>().Should().ContainSingle();
        sp.GetRequiredService<IParcaliSesServisi>().Should().NotBeNull();
        sp.GetRequiredService<IGuvenliKartUretici>().Should().NotBeNull();
        sp.GetRequiredService<IKartDuzeltmeDeposu>().Should().NotBeNull();
        sp.GetRequiredService<IKotaSayaci>().Durumlar().Single(d => d.Ad == KotaSayaci.Azure).Sinir.Should().Be(1234);
    }
}
