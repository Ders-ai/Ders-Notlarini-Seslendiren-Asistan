using SesliAsistan.Business.DTOs.Auth;
using SesliAsistan.Business.DTOs.Documents;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Speech;
using SesliAsistan.Business.TextExtraction;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Interfaces;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request, string? ipAddress, CancellationToken ct = default);
    Task<AuthResponse> LoginAsync(LoginRequest request, string? ipAddress, CancellationToken ct = default);
    Task<AuthResponse> RefreshAsync(string refreshToken, string? ipAddress, CancellationToken ct = default);
    Task LogoutAsync(string refreshToken, string? deviceToken = null, CancellationToken ct = default);
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
}

public interface IEmailSender
{
    Task SendPasswordResetCodeAsync(string toEmail, string code, CancellationToken ct = default);
}

public interface IUserService
{
    Task<UserDto> GetProfileAsync(Guid userId, CancellationToken ct = default);
    Task<UserDto> UpdateProfileAsync(Guid userId, UpdateProfileRequest request, CancellationToken ct = default);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default);
    /// <summary>KVKK: kullanıcının hesabını silme hakkı.</summary>
    Task DeleteAccountAsync(Guid userId, CancellationToken ct = default);
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(User user);
    (string PlainToken, string TokenHash) CreateRefreshToken();
    string HashToken(string token);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string password, string hash);
}

public interface IDocumentService
{
    Task<DocumentDetailDto> UploadAsync(UploadDocumentCommand command, CancellationToken ct = default);
    Task<PagedResult<DocumentListItemDto>> GetListAsync(Guid ownerId, int page, int pageSize, string? search, CancellationToken ct = default);
    Task<DocumentDetailDto> GetDetailAsync(Guid ownerId, Guid documentId, CancellationToken ct = default);
    Task<SectionContentDto> GetSectionAsync(Guid ownerId, Guid documentId, Guid sectionId, CancellationToken ct = default);
    Task DeleteAsync(Guid ownerId, Guid documentId, CancellationToken ct = default);
    Task ReprocessAsync(Guid ownerId, Guid documentId, CancellationToken ct = default);
}

/// <summary>Belgeyi arka planda işleyen (metin çıkarma + konu ağacı) bileşen.</summary>
public interface IDocumentProcessor
{
    Task ProcessAsync(Guid documentId, CancellationToken ct = default);
}

/// <summary>Yükleme isteğini bekletmeden işleme kuyruğu (NFR: asenkron işleme).</summary>
public interface IDocumentProcessingQueue
{
    ValueTask EnqueueAsync(Guid documentId, CancellationToken ct = default);
    IAsyncEnumerable<Guid> DequeueAllAsync(CancellationToken ct);
}

public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string folder, string extension, CancellationToken ct = default);
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct = default);
    Task DeleteAsync(string storageKey, CancellationToken ct = default);
}

public interface IFileValidator
{
    /// <summary>Uzantı, boyut ve dosya imzasını (magic bytes) doğrular; geçerliyse dosya tipini döner.</summary>
    DocumentFileType Validate(string fileName, long length, Stream content);
}

public interface ITextExtractor
{
    DocumentFileType SupportedType { get; }
    Task<ExtractionResult> ExtractAsync(Stream content, CancellationToken ct = default);
}

public interface ITtsProvider
{
    Task<byte[]> SynthesizeAsync(string ssml, string voice, decimal speed, CancellationToken ct = default);
}

public interface ITtsService
{
    Task<AudioResultDto> SynthesizeSectionAudioAsync(Guid userId, Guid documentId, Guid sectionId, string? voice, decimal? speed, CancellationToken ct = default);
    Task<AudioResultDto> SynthesizeSummaryAudioAsync(Guid userId, Guid summaryId, string? voice, decimal? speed, CancellationToken ct = default);
    /// <summary>FG-3: Bölüm sesini parça parça hazırlar; ilk parça hemen üretilir, kalanlar arka plana aktarılır.</summary>
    Task<SectionAudioPartsDto> GetSectionAudioPartsAsync(
        Guid userId, Guid documentId, Guid sectionId, string? voice, decimal? speed, CancellationToken ct = default);
    /// <summary>FG-6: Bölüm dışındaki kısa metinleri (ör. bilgi kartı yüzü) seslendirir; yetki kontrolü çağırandadır.</summary>
    Task<AudioResultDto> SynthesizeTextAudioAsync(Guid documentId, string text, string? voice, decimal? speed, CancellationToken ct = default);
    Task<(Stream Stream, string ContentType, long FileLength)> GetAudioStreamAsync(Guid audioId, CancellationToken ct = default);
    IReadOnlyList<VoiceDto> GetAvailableVoices();
}

/// <summary>
/// FG-3: Ses dosyası bağlantılarını süreli ve imzalı üretir. Oynatıcılar ses dosyasını Authorization başlığı
/// olmadan istediği için bağlantıyı yalnızca imzası geçerli olan istemci kullanabilir.
/// </summary>
public interface IAudioUrlSigner
{
    string CreateUrl(Guid audioId, DateTimeOffset? now = null);
    bool IsValid(Guid audioId, long expiresUnixSeconds, string? signature, DateTimeOffset? now = null);

    /// <summary>Depodaki bir ses dosyası (ör. çevrimdışı indirme parçası) için süreli ve imzalı bağlantı.</summary>
    string CreateFileUrl(string storageKey, DateTimeOffset? now = null);
    bool IsValidFile(string storageKey, long expiresUnixSeconds, string? signature, DateTimeOffset? now = null);
}

public interface IListeningProgressService
{
    Task SaveProgressAsync(Guid userId, Guid documentId, SaveProgressRequest request, CancellationToken ct = default);
    Task<ListeningProgressDto?> GetProgressAsync(Guid userId, Guid documentId, CancellationToken ct = default);
}

public interface ITextRankSummarizer
{
    string Summarize(string text, SummaryLength length);
}

/// <summary>
/// Bölüm başlığını da kullanan özetleyici (ör. yapay zekâ modülündeki paragraf ağırlıklı özetleyici).
/// Kayıtlı değilse <see cref="ITextRankSummarizer"/> kullanılır.
/// </summary>
public interface ITitleAwareSummarizer
{
    string Summarize(string text, string? title, SummaryLength length);
}

/// <param name="Content">Dinlenecek özet metni.</param>
/// <param name="Source">Özeti üreten yöntem (ör. "Groq"); özet kaydına yazılır.</param>
public record GeneratedSummary(string Content, string Source);

/// <summary>
/// Üretken yapay zekâ ile bölüm özeti (ör. kaynak alıntılı Groq özeti). Kullanılamadığında ya da güvenilir özet
/// üretemediğinde null döner, hata atmaz; SummaryService o zaman TextRank özetini kullanır.
/// </summary>
public interface IGenerativeSummarizer
{
    Task<GeneratedSummary?> TrySummarizeAsync(string text, string? title, SummaryLength length, CancellationToken ct = default);
}

/// <summary>Dış üreticiden gelen bilgi kartı. NeedsReview true ise mobilde "Düzenlemeniz önerilir" etiketi gösterilir.</summary>
public record GeneratedFlashcard(string Front, string Back, bool NeedsReview);

/// <summary>
/// Bölümden bilgi kartı üreten dış üretici (ör. kaynak kısıtlı GenAI kart üretimi). Kayıtlı değilse, boş liste dönerse
/// ya da hata verirse FlashcardService kendi kural tabanlı üretimini kullanır.
/// </summary>
public interface IFlashcardContentGenerator
{
    Task<IReadOnlyList<GeneratedFlashcard>> GenerateAsync(Guid documentId, Guid sectionId, int count, CancellationToken ct = default);
}

public interface ISummaryService
{
    Task<SummaryDto> CreateSummaryAsync(Guid userId, Guid documentId, Guid sectionId, SummaryLength length, CancellationToken ct = default);
    Task<SummaryDto> GetSummaryAsync(Guid userId, Guid summaryId, CancellationToken ct = default);
}

// ---- FG-6: Bilgi Kartı ve Test Servisleri ----

public interface IFlashcardService
{
    Task<FlashcardDeckDto> CreateFromSectionAsync(Guid userId, Guid documentId, Guid sectionId, CreateFlashcardsRequest? request, CancellationToken ct = default);
    Task<IReadOnlyList<FlashcardDeckListItemDto>> GetUserDecksAsync(Guid userId, CancellationToken ct = default);
    Task<FlashcardDeckDto> GetDeckAsync(Guid userId, Guid deckId, CancellationToken ct = default);
    Task<FlashcardDto> UpdateCardAsync(Guid userId, Guid cardId, UpdateFlashcardRequest request, CancellationToken ct = default);
    Task DeleteDeckAsync(Guid userId, Guid deckId, CancellationToken ct = default);
    /// <summary>Desteye elle kart ekler (kart sonuna eklenir).</summary>
    Task<FlashcardDto> AddCardAsync(Guid userId, Guid deckId, CreateFlashcardRequest request, CancellationToken ct = default);
    Task DeleteCardAsync(Guid userId, Guid cardId, CancellationToken ct = default);
    Task<AudioResultDto> SynthesizeCardAudioAsync(Guid userId, Guid cardId, string side, string? voice, decimal? speed, CancellationToken ct = default);
}

public interface IQuizService
{
    Task<QuizDetailDto> CreateQuizAsync(Guid userId, Guid documentId, CreateQuizRequest request, CancellationToken ct = default);
    /// <summary>Arka plan işleyicisinin çağırdığı soru üretimi: Pending → Ready / Failed.</summary>
    Task GenerateQuestionsAsync(Guid quizId, int questionCount, CancellationToken ct = default);
    Task<QuizDetailDto> GetQuizAsync(Guid userId, Guid quizId, CancellationToken ct = default);
    Task<QuizAttemptResultDto> SubmitAttemptAsync(Guid userId, Guid quizId, SubmitQuizAttemptRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<QuizAttemptHistoryDto>> GetAttemptsHistoryAsync(Guid userId, Guid quizId, CancellationToken ct = default);
    /// <summary>"Testlerim": kullanıcının testleri, son puanı ve deneme sayısıyla (en yeni önce).</summary>
    Task<IReadOnlyList<QuizListItemDto>> GetUserQuizzesAsync(Guid userId, CancellationToken ct = default);
    Task<QuizQuotaDto> GetQuotaAsync(Guid userId, CancellationToken ct = default);
}

/// <summary>Arka planda seslendirilecek bölüm parçası. Key: metin özeti + ses + hız (aynı parçanın iki kez üretilmemesi için).</summary>
public record AudioPartJob(Guid DocumentId, string Text, string Voice, decimal Speed, string Key);

/// <summary>FG-3: Uzun bölümlerin kalan ses parçalarını arka planda üreten kuyruk. Üretilmekte olan parça tekrar kuyruğa girmez.</summary>
public interface IAudioPartQueue
{
    /// <summary>Parçayı "üretiliyor" olarak işaretler; zaten üretiliyorsa false döner.</summary>
    bool TryBegin(string key);
    void Complete(string key);
    bool IsInProgress(string key);
    /// <summary>Parça zaten üretiliyorsa kuyruğa eklenmez ve false döner.</summary>
    ValueTask<bool> EnqueueAsync(AudioPartJob job, CancellationToken ct = default);
    IAsyncEnumerable<AudioPartJob> DequeueAllAsync(CancellationToken ct);
}

/// <summary>Arka planda üretilecek test işi.</summary>
public record QuizGenerationJob(Guid QuizId, int QuestionCount);

/// <summary>FG-6: GenAI test üretimini HTTP isteğini bekletmeden arka plana aktaran kuyruk.</summary>
public interface IQuizGenerationQueue
{
    ValueTask EnqueueAsync(QuizGenerationJob job, CancellationToken ct = default);
    IAsyncEnumerable<QuizGenerationJob> DequeueAllAsync(CancellationToken ct);
}

// ---- FG-7: İşbirlikçi Ağ Servisleri ----

public interface IFriendshipService
{
    Task<IReadOnlyList<UserSearchDto>> SearchUsersAsync(Guid currentUserId, string query, CancellationToken ct = default);
    Task<FriendDto> SendRequestAsync(Guid currentUserId, Guid addresseeId, CancellationToken ct = default);
    Task<FriendDto> RespondRequestAsync(Guid currentUserId, Guid friendshipId, bool accept, CancellationToken ct = default);
    Task<FriendListDto> GetFriendsAsync(Guid currentUserId, CancellationToken ct = default);
    Task RemoveOrBlockFriendAsync(Guid currentUserId, Guid targetUserId, bool block = false, CancellationToken ct = default);
}

public interface IShareAccessHandler
{
    Task<bool> CanAccessAsync(Guid userId, SharedContent share, CancellationToken ct = default);
}

/// <summary>
/// FG-7: Bir özet, deste veya testi sahibi dışında kimin görebileceğine karar verir.
/// İçerik paylaşılmışsa erişim ShareAccessHandler kurallarıyla (gizlilik düzeyi) belirlenir.
/// </summary>
public interface ISharedContentAccess
{
    Task<bool> CanViewAsync(Guid userId, SharedContentType contentType, Guid contentId, Guid ownerId, CancellationToken ct = default);
}

public interface IShareService
{
    Task<FeedItemDto> CreateShareAsync(Guid userId, ShareContentRequest request, CancellationToken ct = default);
    Task<FeedItemDto> UpdateShareAsync(Guid userId, Guid shareId, UpdateShareRequest request, CancellationToken ct = default);
    Task<CopyShareResultDto> CopyShareAsync(Guid userId, Guid shareId, CancellationToken ct = default);
    /// <summary>Paylaşımı geri alır (paylaşım kaydı silinir; içeriğin kendisi silinmez).</summary>
    Task DeleteShareAsync(Guid userId, Guid shareId, CancellationToken ct = default);
}

/// <summary>Kullanıcının kendi paylaşımları ve profil sayaçları.</summary>
public interface IProfileQueryService
{
    Task<IReadOnlyList<MyShareDto>> GetMySharesAsync(Guid userId, CancellationToken ct = default);
    Task<ProfileStatsDto> GetStatsAsync(Guid userId, CancellationToken ct = default);
}

/// <summary>Yönetim paneli (FG-8): kullanıcı listesi, kullanıcı ayrıntısı ve denetim kaydı.</summary>
public interface IAdminQueryService
{
    Task<PagedResult<AdminUserDto>> GetUsersAsync(string? search, int page, int pageSize, CancellationToken ct = default);
    Task<AdminUserDto> GetUserAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<AuditEntryDto>> GetAuditAsync(int limit, CancellationToken ct = default);
}

/// <summary>
/// Düzeltilen bilgi kartlarını tanım kalıbı çalışması için dışarıya (ör. yapay zekâ modülünün düzeltme deposu) iletir.
/// Kayıtlı değilse düzeltmeler yalnızca veritabanında (flashcard_corrections) tutulur.
/// </summary>
public interface IFlashcardCorrectionSink
{
    Task RecordAsync(string term, string oldDefinition, string newDefinition, bool wasFlagged, CancellationToken ct = default);
}

public interface IFeedService
{
    Task<CursorPagedResult<FeedItemDto>> GetFeedAsync(Guid userId, string? cursor, int pageSize = 20, CancellationToken ct = default);
}

public interface IStudyGroupService
{
    Task<StudyGroupDetailDto> CreateGroupAsync(Guid userId, CreateGroupRequest request, CancellationToken ct = default);
    Task<StudyGroupDetailDto> JoinGroupAsync(Guid userId, JoinGroupRequest request, CancellationToken ct = default);
    Task<StudyGroupDetailDto> GetGroupAsync(Guid userId, Guid groupId, CancellationToken ct = default);
    Task RemoveMemberAsync(Guid currentUserId, Guid groupId, Guid memberId, CancellationToken ct = default);
    /// <summary>Grup sahibi davet kodunu yeniler; eski kod geçersiz olur.</summary>
    Task<StudyGroupDetailDto> RegenerateInviteCodeAsync(Guid currentUserId, Guid groupId, CancellationToken ct = default);
    /// <summary>Grup sahibi grubu siler; gruba yapılan paylaşımlar "Özel" düzeye çekilir.</summary>
    Task DeleteGroupAsync(Guid currentUserId, Guid groupId, CancellationToken ct = default);
    /// <summary>Kullanıcının üye olduğu (ya da kurduğu) gruplar.</summary>
    Task<IReadOnlyList<StudyGroupListItemDto>> GetMyGroupsAsync(Guid userId, CancellationToken ct = default);
}

/// <summary>FG-7: Grup içi sohbet ve gruba yapılan paylaşımlar. Yalnızca grup üyeleri erişebilir.</summary>
public interface IGroupMessageService
{
    /// <summary>Mesajlar eskiden yeniye; before verilirse o andan önceki (daha eski) sayfa döner.</summary>
    Task<GroupMessagePageDto> GetMessagesAsync(Guid userId, Guid groupId, DateTime? before, int limit, CancellationToken ct = default);
    Task<GroupMessageDto> SendAsync(Guid userId, Guid groupId, SendGroupMessageRequest request, CancellationToken ct = default);
    /// <summary>Mesajı gönderen ya da grup sahibi siler.</summary>
    Task DeleteAsync(Guid userId, Guid groupId, Guid messageId, CancellationToken ct = default);
    /// <summary>Gruba paylaşılan içerikler (en yeni önce; kaldırılanlar hariç).</summary>
    Task<IReadOnlyList<FeedItemDto>> GetSharesAsync(Guid userId, Guid groupId, CancellationToken ct = default);
}

/// <summary>Yeni grup mesajını grubun bağlı üyelerine anlık iletir (API katmanında SignalR).</summary>
public interface IGroupMessagePublisher
{
    Task PublishAsync(IReadOnlyCollection<Guid> memberIds, GroupMessageDto message, CancellationToken ct = default);
    Task PublishDeletedAsync(IReadOnlyCollection<Guid> memberIds, Guid groupId, Guid messageId, CancellationToken ct = default);
}

public interface INotificationService
{
    Task<IReadOnlyList<NotificationDto>> GetNotificationsAsync(Guid userId, CancellationToken ct = default);
    Task MarkAsReadAsync(Guid userId, CancellationToken ct = default);
    Task SendNotificationAsync(Guid userId, string title, string message, CancellationToken ct = default);
    /// <summary>Türü ve (varsa) açılacak kaydı belli bildirim; telefon bildirimi kullanıcının tür ayarına göre gider.</summary>
    Task SendNotificationAsync(Guid userId, NotificationType type, string title, string message, Guid? targetId = null, CancellationToken ct = default);
    /// <summary>Aynı bildirimi birden fazla kullanıcıya tek kayıt işlemiyle gönderir.</summary>
    Task SendNotificationsAsync(IEnumerable<Guid> userIds, string title, string message, CancellationToken ct = default);
    Task SendNotificationsAsync(IEnumerable<Guid> userIds, NotificationType type, string title, string message, Guid? targetId = null, CancellationToken ct = default);
}

// ---- FG-7: Telefon bildirimleri (push) ----

/// <summary>Kullanıcının SignalR ile bağlı olup olmadığını izler; bağlı kullanıcıya telefon bildirimi gönderilmez.</summary>
public interface IUserPresence
{
    void Connected(Guid userId);
    void Disconnected(Guid userId);
    bool IsOnline(Guid userId);
}

/// <summary>Tek bir cihaza gidecek telefon bildirimi. Gövdede kişisel veri veya ders notu metni bulunmaz.</summary>
public record PushMessage(string Token, string Title, NotificationType Type, Guid? TargetId, Guid NotificationId);

/// <summary>Telefon bildirimlerini istek akışını bekletmeden arka planda toplu gönderilmek üzere biriktirir.</summary>
public interface IPushNotificationQueue
{
    ValueTask EnqueueAsync(PushMessage message, CancellationToken ct = default);
    ValueTask<bool> WaitToReadAsync(CancellationToken ct);
    bool TryRead([System.Diagnostics.CodeAnalysis.MaybeNullWhen(false)] out PushMessage message);
}

/// <summary>Gönderim sonucu: InvalidTokens, servisin "DeviceNotRegistered" dediği (silinmesi gereken) anahtarlardır.</summary>
public record PushSendResult(int Sent, int Failed, IReadOnlyList<string> InvalidTokens);

/// <summary>Telefon bildirimi sağlayıcısı (Expo Push Service).</summary>
public interface IPushSender
{
    Task<PushSendResult> SendAsync(IReadOnlyList<PushMessage> messages, CancellationToken ct = default);
}

/// <summary>Kaydedilen bildirimleri; kullanıcı bağlı değilse ve türün ayarı açıksa telefon bildirimi kuyruğuna ekler.</summary>
public interface IPushNotificationDispatcher
{
    Task DispatchAsync(IReadOnlyList<Notification> notifications, CancellationToken ct = default);
}

public interface IDeviceService
{
    Task<DeviceDto> RegisterAsync(Guid userId, RegisterDeviceRequest request, CancellationToken ct = default);
    Task RemoveAsync(Guid userId, Guid deviceId, CancellationToken ct = default);
}

public interface INotificationSettingsService
{
    Task<NotificationSettingsDto> GetAsync(Guid userId, CancellationToken ct = default);
    Task<NotificationSettingsDto> UpdateAsync(Guid userId, NotificationSettingsDto settings, CancellationToken ct = default);
}

/// <summary>
/// FG-7: Kaydedilen bildirimi o an bağlı olan istemcilere anlık iletir (API katmanında SignalR ile uygulanır).
/// İletim başarısız olsa da bildirim veritabanında kalır; istemci REST uç noktasından çeker.
/// </summary>
public interface INotificationPublisher
{
    Task PublishAsync(Guid userId, NotificationDto notification, CancellationToken ct = default);
}

// ---- FG-8: Yönetim Paneli ve Moderasyon ----

public interface IModerationService
{
    Task<ContentReportDto> ReportContentAsync(Guid userId, CreateReportRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<ContentReportDto>> GetReportsAsync(Guid adminId, CancellationToken ct = default);
    Task ReviewReportAsync(Guid adminId, Guid reportId, ReviewReportRequest request, CancellationToken ct = default);
    Task UpdateUserStatusAsync(Guid adminId, Guid targetUserId, UpdateUserStatusRequest request, CancellationToken ct = default);
    Task<AdminStatsDto> GetStatsAsync(Guid adminId, CancellationToken ct = default);
}


// ---- Hafta 8: Aralıklı tekrar (Leitner) ----

public interface IReviewService
{
    /// <summary>Tekrar zamanı gelmiş kartlar: önce gecikmiş olanlar, sonra yeni kartlar. deckId verilmezse tüm desteler.</summary>
    Task<IReadOnlyList<SesliAsistan.Business.DTOs.Learning.DueCardDto>> GetDueCardsAsync(Guid userId, Guid? deckId, int limit, CancellationToken ct = default);

    /// <summary>Karta verilen cevabı kaydeder; kartın yeni kutusunu ve bir sonraki tekrar zamanını döner.</summary>
    Task<SesliAsistan.Business.DTOs.Learning.ReviewResultDto> SubmitAsync(Guid userId, Guid cardId, SesliAsistan.Business.DTOs.Learning.SubmitReviewRequest request, CancellationToken ct = default);

    Task<SesliAsistan.Business.DTOs.Learning.DeckReviewStatsDto> GetDeckStatsAsync(Guid userId, Guid deckId, CancellationToken ct = default);
}

/// <param name="DueCount">Kullanıcının tekrar zamanı gelmiş kart sayısı.</param>
public record DueReminder(Guid UserId, int DueCount);

/// <summary>Tekrar hatırlatmasını kullanıcıya iletir (varsayılan: uygulama içi + telefon bildirimi).</summary>
public interface IReviewReminderSender
{
    Task SendAsync(DueReminder reminder, CancellationToken ct = default);
}

public interface IReviewReminderService
{
    /// <summary>Tekrar zamanı gelmiş kartı olan kullanıcılara hatırlatma gönderir; gönderilen kullanıcı sayısını döner.</summary>
    Task<int> SendDueRemindersAsync(CancellationToken ct = default);
}
