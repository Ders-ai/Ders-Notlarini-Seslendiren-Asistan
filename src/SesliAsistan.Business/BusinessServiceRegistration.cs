using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Services;
using SesliAsistan.Business.TextExtraction;

namespace SesliAsistan.Business;

public static class BusinessServiceRegistration
{
    public static IServiceCollection AddBusiness(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));
        services.Configure<TtsOptions>(configuration.GetSection(TtsOptions.SectionName));
        services.Configure<GroqOptions>(configuration.GetSection(GroqOptions.SectionName));
        services.Configure<ExpoPushOptions>(configuration.GetSection(ExpoPushOptions.SectionName));
        services.Configure<ReviewReminderOptions>(configuration.GetSection(ReviewReminderOptions.SectionName));

        services.AddValidatorsFromAssembly(typeof(BusinessServiceRegistration).Assembly);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IFileValidator, FileValidator>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();
        services.AddSingleton<IDocumentProcessingQueue, DocumentProcessingQueue>();
        services.AddSingleton<IQuizGenerationQueue, QuizGenerationQueue>();
        services.AddSingleton<IAudioUrlSigner, AudioUrlSigner>();
        services.AddSingleton<IAudioPartQueue, AudioPartQueue>();
        services.AddSingleton<IUserPresence, UserPresenceTracker>();
        services.AddSingleton<IPushNotificationQueue, PushNotificationQueue>();
        services.AddHttpClient<IPushSender, ExpoPushSender>(client => client.Timeout = TimeSpan.FromSeconds(15));
        // API katmanı SignalR uygulamasını kaydeder; kaydedilmezse bildirimler yalnızca veritabanına yazılır
        services.TryAddSingleton<INotificationPublisher>(NullNotificationPublisher.Instance);
        services.TryAddSingleton<IGroupMessagePublisher>(NullGroupMessagePublisher.Instance);
        services.AddSingleton<IEmailSender, LoggerEmailSender>();
        services.AddSingleton<ITextRankSummarizer, SesliAsistan.Business.Speech.TextRankSummarizer>();
        services.AddSingleton<SesliAsistan.Business.Speech.IKeyTermExtractor, SesliAsistan.Business.Speech.KeyTermExtractor>();
        services.AddSingleton<SesliAsistan.Business.Speech.IDefinitionMatcher, SesliAsistan.Business.Speech.DefinitionMatcher>();
        services.AddSingleton<SesliAsistan.Business.Speech.IQuizValidator, SesliAsistan.Business.Speech.QuizValidator>();

        services.AddHttpClient<ITtsProvider, SesliAsistan.Business.Speech.AzureSpeechTtsProvider>();
        services.AddHttpClient<SesliAsistan.Business.Speech.IQuizGenerator, SesliAsistan.Business.Speech.GroqQuizGenerator>((sp, client) =>
        {
            // Groq anahtarı tanımlıysa Authorization başlığı eklenir; tanımlı değilse üretici sahte (mock) moda düşer.
            var groq = sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<GroqOptions>>().Value;
            if (!string.IsNullOrWhiteSpace(groq.ApiKey))
                client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", groq.ApiKey);
            client.Timeout = TimeSpan.FromSeconds(60);
        });

        services.AddSingleton<ITextExtractor, PdfTextExtractor>();
        services.AddSingleton<ITextExtractor, DocxTextExtractor>();

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IDocumentService, DocumentService>();
        services.AddScoped<IDocumentProcessor, DocumentProcessor>();
        services.AddScoped<ITtsService, TtsService>();
        services.AddScoped<IListeningProgressService, ListeningProgressService>();
        services.AddScoped<ISummaryService, SummaryService>();
        services.AddScoped<IFlashcardService, FlashcardService>();
        services.AddScoped<IQuizService, QuizService>();
        services.AddScoped<IFriendshipService, FriendshipService>();
        services.AddScoped<IShareAccessHandler, ShareAccessHandler>();
        services.AddScoped<ISharedContentAccess, SharedContentAccess>();
        services.AddScoped<IShareService, ShareService>();
        services.AddScoped<IFeedService, FeedService>();
        services.AddScoped<IStudyGroupService, StudyGroupService>();
        services.AddScoped<IGroupMessageService, GroupMessageService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IPushNotificationDispatcher, PushNotificationDispatcher>();
        services.AddScoped<IDeviceService, DeviceService>();
        services.AddScoped<INotificationSettingsService, NotificationSettingsService>();
        services.AddScoped<IModerationService, ModerationService>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IProfileQueryService, ProfileQueryService>();
        services.AddScoped<IAdminQueryService, AdminQueryService>();
        services.AddScoped<IReviewReminderService, ReviewReminderService>();
        services.TryAddScoped<IReviewReminderSender, NotificationReviewReminderSender>();
        return services;
    }
}
