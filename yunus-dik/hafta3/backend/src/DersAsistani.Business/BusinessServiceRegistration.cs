using DersAsistani.Business.Abstract;
using DersAsistani.Business.Concrete;
using DersAsistani.Business.Integrations;
using DersAsistani.Business.Learning;
using DersAsistani.Business.Options;
using DersAsistani.Business.TextProcessing;
using DersAsistani.DataAccess;
using DersAsistani.Entities.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DersAsistani.Business;

public static class BusinessServiceRegistration
{
    public static IServiceCollection AddBusiness(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddDataAccess(configuration);

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.SectionName));
        services.Configure<AiServiceOptions>(configuration.GetSection(AiServiceOptions.SectionName));
        services.Configure<ReviewReminderOptions>(configuration.GetSection(ReviewReminderOptions.SectionName));

        // Redis bağlantısı tanımlıysa Redis, değilse bellek içi önbellek (Redis'siz geliştirme için).
        var redis = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redis))
            services.AddStackExchangeRedisCache(o => { o.Configuration = redis; o.InstanceName = "dersasistani:"; });
        else
            services.AddDistributedMemoryCache();

        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddScoped<ITokenService, JwtTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        // Bilgi kartları ve aralıklı tekrar (Leitner)
        services.AddSingleton(TimeProvider.System);
        services.AddScoped<IFlashcardDeckService, FlashcardDeckService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IReviewReminderSender, LoggingReviewReminderSender>();
        services.AddHostedService<ReviewReminderWorker>();

        // Metin çıkarma ve konu ağacı (Yunus Dik, Hafta 3): PdfPig + OpenXML SDK, arka plan kuyruğu.
        services.AddSingleton<ITextExtractor, PdfTextExtractor>();
        services.AddSingleton<ITextExtractor, DocxTextExtractor>();
        services.AddSingleton<IDocumentTextProcessor, DocumentTextProcessor>();
        services.AddSingleton<DocumentProcessingQueue>();
        services.AddHostedService<DocumentProcessingWorker>();

        // AiService:BaseUrl doluysa belge dış (Python) servise gönderilir; boşsa backend içinde işlenir.
        if (!string.IsNullOrWhiteSpace(configuration[$"{AiServiceOptions.SectionName}:BaseUrl"]))
        {
            services.AddHttpClient<IAiProcessingClient, HttpAiProcessingClient>((sp, http) =>
            {
                var baseUrl = sp.GetRequiredService<IOptions<AiServiceOptions>>().Value.BaseUrl!;
                http.BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/");
                http.Timeout = TimeSpan.FromSeconds(10);
            });
        }
        else
        {
            services.AddScoped<IAiProcessingClient, InProcessAiProcessingClient>();
        }

        return services;
    }
}
