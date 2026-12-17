using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.YapayZeka.Hafta8.Ozet;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;
using SesliAsistan.YapayZeka.Hafta9.Ozet;

namespace SesliAsistan.YapayZeka.Hafta9;

public static class YapayZekaHafta9Kaydi
{
    /// <summary>
    /// Hafta 9 servislerini kaydeder.
    /// Sıra: AddBusiness → AddYapayZekaYedekleri → AddYapayZekaHafta7 → AddYapayZekaHafta8 → AddYapayZekaHafta9.
    /// - IKaynakliKartUretimServisi: kaynak kısıtlı GenAI bilgi kartları (yedek: Hafta 7–8 kural tabanlı kartlar).
    /// - ITextRankSummarizer / IBaslikliOzetleyici: paragraf başı/sonu %20 bonuslu özetleyici.
    /// - IGroqOzetServisi: kaynak alıntılı Groq sesli özeti (yedek: paragraf ağırlıklı TextRank özeti).
    /// </summary>
    public static IServiceCollection AddYapayZekaHafta9(this IServiceCollection services, IConfiguration configuration)
    {
        // Bilgi kartı istem mühendisliği
        services.TryAddSingleton<KartDogrulayici>();
        services.TryAddScoped<IBolumOkuyucu, EfBolumOkuyucu>();
        services.AddHttpClient<IKartModeli, GroqKartModeli>(c => c.Timeout = TimeSpan.FromSeconds(30));
        services.TryAddScoped<IKaynakliKartUretimServisi, KaynakliKartUretimServisi>();

        // Kısa özet: paragraf konum ağırlığı
        services.RemoveAll<ITextRankSummarizer>();
        services.RemoveAll<IBaslikliOzetleyici>();
        services.AddSingleton<ParagrafAgirlikliOzetleyici>();
        services.AddSingleton<ITextRankSummarizer>(sp => sp.GetRequiredService<ParagrafAgirlikliOzetleyici>());
        services.AddSingleton<IBaslikliOzetleyici>(sp => sp.GetRequiredService<ParagrafAgirlikliOzetleyici>());

        // Groq sesli özeti: kartlarla aynı model (GroqIstek gövdesi, kota sayacı), ayrı istem ve doğrulayıcı
        services.AddOptions<GroqOzetAyarlari>().Bind(configuration.GetSection(GroqOzetAyarlari.SectionName));
        services.TryAddSingleton<OzetDogrulayici>();
        services.TryAddSingleton<OzetParcaOnbellegi>();
        services.TryAddSingleton<IDakikalikTokenButcesi>(sp => new DakikalikTokenButcesi(
            sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GroqOzetAyarlari>>().Value.DakikalikTokenSiniri));
        services.TryAddScoped<IGroqOzetServisi, GroqOzetServisi>();

        return services;
    }
}
