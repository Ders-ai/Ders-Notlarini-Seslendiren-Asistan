using DersAsistani.Core.Results;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Identity;

namespace DersAsistani.Business.Abstract;

public interface IAuthService
{
    Task<ServiceResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<ServiceResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);
}

public interface IUserService
{
    Task<ServiceResult<UserDto>> GetProfileAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<List<UserDto>>> ListAsync(CancellationToken ct = default);
}

public interface ITokenService
{
    (string Token, DateTime ExpiresAt) CreateAccessToken(User user, IEnumerable<string> roles);
}

public interface IDocumentService
{
    Task<ServiceResult<DocumentDto>> UploadAsync(Guid userId, UploadDocumentCommand command, CancellationToken ct = default);
    Task<ServiceResult<List<DocumentDto>>> ListMineAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<DocumentDto>> GetAsync(Guid userId, Guid documentId, CancellationToken ct = default);
    Task<ServiceResult<List<SectionNodeDto>>> GetTreeAsync(Guid userId, Guid documentId, CancellationToken ct = default);
    Task<ServiceResult> DeleteAsync(Guid userId, Guid documentId, CancellationToken ct = default);

    /// <summary>Konu ağacında seçilen bölümün metni (TTS girdisi).</summary>
    Task<ServiceResult<SectionContentDto>> GetSectionAsync(Guid userId, Guid documentId, Guid sectionId, CancellationToken ct = default);

    /// <summary>Başarısız olmuş (veya yeniden ayrıştırılmak istenen) belgeyi tekrar işleme kuyruğuna alır.</summary>
    Task<ServiceResult<DocumentDto>> ReprocessAsync(Guid userId, Guid documentId, CancellationToken ct = default);

    /// <summary>AI servisinden gelen ayrıştırma sonucunu kaydeder (iç uç nokta).</summary>
    Task<ServiceResult> ApplyProcessingResultAsync(Guid documentId, ProcessingResultRequest result, CancellationToken ct = default);
}

public interface IFileStorage
{
    Task<string> SaveAsync(string relativePath, Stream content, CancellationToken ct = default);
    Task DeleteAsync(string relativePath, CancellationToken ct = default);
    /// <summary>Kayıtlı dosyayı okumak için açar. Dosya yoksa <see cref="FileNotFoundException"/> fırlatır.</summary>
    Task<Stream> OpenReadAsync(string relativePath, CancellationToken ct = default);
}

/// <summary>
/// Belge işleme hattının giriş noktası (Yunus'un modülü). Varsayılan uygulama backend içindeki
/// metin çıkarma kuyruğudur (InProcessAiProcessingClient); AiService:BaseUrl doluysa dış Python servisi kullanılır.
/// </summary>
public interface IAiProcessingClient
{
    Task<bool> RequestDocumentProcessingAsync(Guid documentId, string storagePath, CancellationToken ct = default);
}

public interface IFlashcardDeckService
{
    Task<ServiceResult<DeckDto>> CreateAsync(Guid userId, CreateDeckRequest request, CancellationToken ct = default);
    Task<ServiceResult<List<DeckDto>>> ListMineAsync(Guid userId, CancellationToken ct = default);
    Task<ServiceResult<DeckDetailDto>> GetAsync(Guid userId, Guid deckId, CancellationToken ct = default);
    Task<ServiceResult<FlashcardDto>> AddCardAsync(Guid userId, Guid deckId, CreateFlashcardRequest request, CancellationToken ct = default);
}

/// <summary>Aralıklı tekrar (Leitner kutu sistemi) modülü.</summary>
public interface IReviewService
{
    Task<ServiceResult<List<DueCardDto>>> GetDueCardsAsync(Guid userId, Guid? deckId, int limit, CancellationToken ct = default);
    Task<ServiceResult<ReviewResultDto>> SubmitAsync(Guid userId, Guid cardId, SubmitReviewRequest request, CancellationToken ct = default);
    Task<ServiceResult<DeckReviewStatsDto>> GetDeckStatsAsync(Guid userId, Guid deckId, CancellationToken ct = default);
}

/// <summary>
/// Tekrar günü gelen kartlar için kullanıcıya hatırlatma gönderir. Varsayılan uygulama yalnızca
/// loglar; telefon bildirimi (Expo) servisi bu arayüzü uygulayarak devreye alınır.
/// </summary>
public interface IReviewReminderSender
{
    Task SendAsync(DueReminder reminder, CancellationToken ct = default);
}
