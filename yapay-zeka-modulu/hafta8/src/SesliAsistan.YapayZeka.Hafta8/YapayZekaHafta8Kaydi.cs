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
using SesliAsistan.YapayZeka.Hafta8.Cevrimdisi;
using SesliAsistan.YapayZeka.Hafta8.Kartlar;
using SesliAsistan.YapayZeka.Hafta8.Ozet;
using SesliAsistan.YapayZeka.Hafta8.Vurgulama;

namespace SesliAsistan.YapayZeka.Hafta8;

public static class YapayZekaHafta8Kaydi
{
    /// <summary>
    /// Hafta 8 servislerini kaydeder. Sıra: AddBusiness → AddYapayZekaYedekleri → AddYapayZekaHafta7 → AddYapayZekaHafta8.
    /// </summary>
    public static IServiceCollection AddYapayZekaHafta8(this IServiceCollection services, IConfiguration configuration)
    {
        // Daha doğru bilgi kartları
        services.RemoveAll<IKeyTermExtractor>();
        services.AddSingleton<IKeyTermExtractor>(_ => new TerimFiltresi(new KeyTermExtractor()));
        services.RemoveAll<IDefinitionMatcher>();
        services.AddSingleton<IDefinitionMatcher>(_ => new GenisTanimEslestirici(new DefinitionMatcher()));
        services.RemoveAll<IKartGuvenDegerlendirici>();
        services.AddSingleton<IKartGuvenDegerlendirici>(_ => new GenisKartGuvenDegerlendirici());

        // Daha iyi kısa özet
        services.RemoveAll<ITextRankSummarizer>();
        services.AddSingleton<KonumAgirlikliOzetleyici>();
        services.AddSingleton<ITextRankSummarizer>(sp => sp.GetRequiredService<KonumAgirlikliOzetleyici>());
        services.AddSingleton<IBaslikliOzetleyici>(sp => sp.GetRequiredService<KonumAgirlikliOzetleyici>());

        // Okunan cümleyi vurgulama
        services.TryAddSingleton<IAzureKonusmaIstemcisi, AzureSdkKonusmaIstemcisi>();
        services.AddTransient<IZamanlamaliTts>(sp => new YedekliZamanlamaliTts(
            sp.GetRequiredService<IAzureKonusmaIstemcisi>(),
            () => sp.GetRequiredService<ITtsProvider>(),
            sp.GetRequiredService<IKotaSayaci>(),
            () => !string.IsNullOrWhiteSpace(sp.GetRequiredService<IOptions<TtsOptions>>().Value.AzureApiKey),
            sp.GetRequiredService<ILogger<YedekliZamanlamaliTts>>()));

        services.RemoveAll<IParcaliSesServisi>();
        services.AddSingleton<VurgulamaliParcaliSesServisi>(sp => new VurgulamaliParcaliSesServisi(
            sp.GetRequiredService<IZamanlamaliTts>(),
            sp.GetRequiredService<IFileStorage>(),
            sp.GetRequiredService<IOptions<ParcaliSesOptions>>(),
            sp.GetRequiredService<ILogger<ParcaliSesServisi>>()));
        services.AddSingleton<IParcaliSesServisi>(sp => sp.GetRequiredService<VurgulamaliParcaliSesServisi>());
        services.AddSingleton<ICumleZamanlamaDeposu>(sp => sp.GetRequiredService<VurgulamaliParcaliSesServisi>());

        // Çevrimdışı dinleme
        services.AddSingleton<IIndirmePaketiServisi>(sp => new IndirmePaketiServisi(
            sp.GetRequiredService<IParcaliSesServisi>(),
            sp.GetRequiredService<IFileStorage>(),
            sp.GetRequiredService<ICumleZamanlamaDeposu>()));

        return services;
    }
}
