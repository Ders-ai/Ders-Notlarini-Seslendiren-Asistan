using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka;

public static class YapayZekaYedekKaydi
{
    /// <summary>
    /// Yedekli TTS (Azure → Piper) ve yedekli soru üretimini (Groq → Ollama → Mock) kaydeder.
    /// AddBusinessServices(...) çağrısından SONRA çağrılmalıdır; mevcut ITtsProvider ve IQuizGenerator
    /// kayıtlarını yedekli sürümlerle değiştirir.
    /// </summary>
    public static IServiceCollection AddYapayZekaYedekleri(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PiperOptions>(configuration.GetSection(PiperOptions.SectionName));
        services.Configure<OllamaOptions>(configuration.GetSection(OllamaOptions.SectionName));
        services.Configure<YedekDavranisOptions>(configuration.GetSection(YedekDavranisOptions.SectionName));

        services.TryAddSingleton<IIslemCalistirici, IslemCalistirici>();
        services.AddTransient<PiperTtsProvider>();

        // Azure sınıfı artık doğrudan ITtsProvider değil, yedekli sağlayıcının birincili
        services.AddHttpClient<AzureSpeechTtsProvider>();
        services.RemoveAll<ITtsProvider>();
        // Birden fazla public constructor olduğu için açık fabrika ile kurulur
        services.AddTransient<ITtsProvider>(sp => new YedekliTtsProvider(
            sp.GetRequiredService<AzureSpeechTtsProvider>(),
            sp.GetRequiredService<PiperTtsProvider>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<SesliAsistan.Business.Options.TtsOptions>>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<YedekDavranisOptions>>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<YedekliTtsProvider>>()));

        services.AddHttpClient<KatiGroqSoruUretici>(c => c.Timeout = TimeSpan.FromSeconds(60));
        services.AddHttpClient<OllamaSoruUretici>((sp, c) =>
        {
            var o = configuration.GetSection(OllamaOptions.SectionName).Get<OllamaOptions>() ?? new OllamaOptions();
            c.Timeout = TimeSpan.FromSeconds(Math.Max(10, o.TimeoutSeconds));
        });
        services.RemoveAll<IQuizGenerator>();
        services.AddTransient<IQuizGenerator>(sp => new YedekliSoruUretici(
            sp.GetRequiredService<KatiGroqSoruUretici>(),
            sp.GetRequiredService<OllamaSoruUretici>(),
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<YedekDavranisOptions>>(),
            sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<YedekliSoruUretici>>()));

        return services;
    }
}
