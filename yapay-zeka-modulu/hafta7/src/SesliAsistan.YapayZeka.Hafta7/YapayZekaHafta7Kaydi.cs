using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Hafta7.Ses;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta7;

public static class YapayZekaHafta7Kaydi
{
    /// <summary>
    /// Hafta 7 servislerini kaydeder. Sıra: AddBusiness → AddYapayZekaYedekleri → AddYapayZekaHafta7.
    /// - Kota takibi: Azure ve Groq çağrıları sayılır, kota dolmadan yedeğe geçilir.
    /// - IGuvenliKartUretici: NeedsReview kararlı kart üretimi.
    /// - IKartDuzeltmeDeposu: kullanıcı düzeltmelerinin saklanması.
    /// - IParcaliSesServisi: ilk ses parçasının hemen dönmesi.
    /// </summary>
    public static IServiceCollection AddYapayZekaHafta7(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<KotaOptions>(configuration.GetSection(KotaOptions.SectionName));
        services.Configure<ParcaliSesOptions>(configuration.GetSection(ParcaliSesOptions.SectionName));

        services.TryAddSingleton<IKotaSayaci, KotaSayaci>();
        services.TryAddSingleton<IKartGuvenDegerlendirici, KartGuvenDegerlendirici>();
        services.TryAddSingleton<IGuvenliKartUretici, GuvenliKartUretici>();
        services.TryAddSingleton<IKartDuzeltmeDeposu>(_ =>
            new JsonlKartDuzeltmeDeposu(configuration["KartDuzeltmeleri:DosyaYolu"] ?? "storage/kart-duzeltmeleri.jsonl"));

        // Seslendirme: Azure (kota sayaçlı) → Piper
        services.RemoveAll<ITtsProvider>();
        services.AddTransient<ITtsProvider>(sp =>
        {
            var piper = sp.GetRequiredService<PiperTtsProvider>();
            var tts = sp.GetRequiredService<IOptions<TtsOptions>>().Value;
            var davranis = sp.GetRequiredService<IOptions<YedekDavranisOptions>>().Value;
            return new YedekliTtsProvider(
                new KotaliTtsProvider(sp.GetRequiredService<AzureSpeechTtsProvider>(), sp.GetRequiredService<IKotaSayaci>()),
                piper,
                () => !string.IsNullOrWhiteSpace(tts.AzureApiKey),
                () => piper.Kullanilabilir,
                TimeSpan.FromMinutes(davranis.BirincilBeklemeDakika),
                sp.GetRequiredService<ILogger<YedekliTtsProvider>>(),
                TimeProvider.System);
        });

        // Test soruları: Groq (kota sayaçlı) → Ollama → Mock
        services.RemoveAll<IQuizGenerator>();
        services.AddTransient<IQuizGenerator>(sp =>
        {
            var groq = sp.GetRequiredService<KatiGroqSoruUretici>();
            var ollama = sp.GetRequiredService<OllamaSoruUretici>();
            var davranis = sp.GetRequiredService<IOptions<YedekDavranisOptions>>().Value;
            return new YedekliSoruUretici(
                new IHaricTutabilenSoruUretici[]
                {
                    new KotaliSoruUretici(new YedekliSoruUretici.Sarmal("Groq", groq.UretAsync), sp.GetRequiredService<IKotaSayaci>()),
                    new YedekliSoruUretici.Sarmal("Ollama", ollama.UretAsync)
                },
                new MockQuizGenerator(),
                davranis.EksikSoruYenidenDeneme,
                sp.GetRequiredService<ILogger<YedekliSoruUretici>>());
        });

        services.TryAddSingleton<IParcaliSesServisi>(sp => new ParcaliSesServisi(
            () => sp.GetRequiredService<ITtsProvider>(),
            sp.GetRequiredService<IFileStorage>(),
            sp.GetRequiredService<IOptions<ParcaliSesOptions>>(),
            sp.GetRequiredService<ILogger<ParcaliSesServisi>>()));

        return services;
    }
}
