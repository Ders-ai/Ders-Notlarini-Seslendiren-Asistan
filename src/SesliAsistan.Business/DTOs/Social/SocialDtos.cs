using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.DTOs.Social;

// ---- FG-7: Kullanıcı Arama ve Arkadaşlık ----
public record UserSearchDto(Guid Id, string FullName);

public record SendFriendRequest(Guid AddresseeId);

public record RespondFriendRequest(bool Accept);

public record FriendDto(
    Guid FriendshipId,
    Guid UserId,
    string FullName,
    FriendshipStatus Status,
    bool IsOutgoing,
    DateTime CreatedAt);

public record FriendListDto(
    IReadOnlyList<FriendDto> Friends,
    IReadOnlyList<FriendDto> PendingIncoming,
    IReadOnlyList<FriendDto> PendingOutgoing);

// ---- FG-7: Çalışma Grupları ----
public record CreateGroupRequest(string Name, string? Description = null);

public record JoinGroupRequest(string InviteCode);

public record GroupMemberDto(
    Guid UserId,
    string FullName,
    GroupRole Role,
    DateTime JoinedAt);

public record StudyGroupDetailDto(
    Guid Id,
    string Name,
    string? Description,
    string InviteCode,
    Guid OwnerId,
    bool IsOwner,
    IReadOnlyList<GroupMemberDto> Members);

public record StudyGroupListItemDto(
    Guid Id,
    string Name,
    string? Description,
    int MemberCount,
    GroupRole MyRole);

// ---- FG-7: İçerik Paylaşımı ve Akış ----
/// <summary>Grup sohbetindeki mesaj. İstemci gönderenin kendisi olup olmadığını Sender.Id ile anlar.</summary>
public record GroupMessageDto(
    Guid Id,
    Guid GroupId,
    UserSummaryDto Sender,
    string Text,
    DateTime CreatedAt);

/// <summary>Sohbet sayfası: mesajlar eskiden yeniye sıralıdır; HasMore true ise daha eski mesaj vardır.</summary>
public record GroupMessagePageDto(IReadOnlyList<GroupMessageDto> Items, bool HasMore);

public record SendGroupMessageRequest(string Text);

public record ShareContentRequest(
    SharedContentType ContentType,
    Guid ContentId,
    PrivacyLevel Privacy,
    Guid? GroupId = null);

public record UpdateShareRequest(
    PrivacyLevel Privacy,
    Guid? GroupId = null);

public record UserSummaryDto(Guid Id, string DisplayName);

public record FeedItemDto(
    Guid ShareId,
    SharedContentType ContentType,
    Guid ContentId,
    string Title,
    UserSummaryDto Owner,
    PrivacyLevel Visibility,
    int ItemCount,
    DateTime CreatedAt);

public record CursorPagedResult<T>(
    IReadOnlyList<T> Items,
    string? NextCursor);

public record CopyShareResultDto(
    Guid NewContentId,
    SharedContentType ContentType,
    string Message);

// ---- FG-7: Bildirimler ----
public record NotificationDto(
    Guid Id,
    string Title,
    string Message,
    bool IsRead,
    DateTime CreatedAt,
    NotificationType Type = NotificationType.General,
    Guid? TargetId = null);

// ---- FG-7: Telefon bildirimleri (push) ----

/// <summary>Cihaz kaydı. Token: Expo push anahtarı; Platform: "android" veya "ios".</summary>
public record RegisterDeviceRequest(string Token, string Platform);

public record DeviceDto(Guid Id, string Platform, DateTime CreatedAt);

/// <summary>Telefon bildirimi tercihleri. Uygulama içi bildirimler bu ayarlardan etkilenmez.</summary>
public record NotificationSettingsDto(
    bool FriendRequests,
    bool GroupShares,
    bool QuizReady,
    bool ReportResults,
    bool ReviewReminders);

// ---- FG-8: Şikâyet ve Moderasyon (Yönetim Paneli) ----
public record CreateReportRequest(Guid SharedContentId, string Reason);

public record ContentReportDto(
    Guid Id,
    Guid SharedContentId,
    string ContentTitle,
    SharedContentType ContentType,
    Guid ReporterId,
    string ReporterName,
    string Reason,
    ReportStatus Status,
    int ReportCount,
    DateTime CreatedAt);

public record ReviewReportRequest(ReportStatus Decision, string? Note = null);

public record UpdateUserStatusRequest(bool IsSuspended, int? SuspendDays = null, string? Reason = null);

public record AdminStatsDto(
    int TotalUsers,
    int ActiveUsers7Days,
    int TotalDocuments,
    int TotalSharedContents,
    int OpenReportsCount,
    int TotalTtsGenerated,
    int TotalQuizzesGenerated);

/// <summary>
/// Yönetim paneli kullanıcı satırı. Reports: kullanıcının içeriklerine gelen şikâyet sayısı.
/// Role, giriş yanıtındaki kullanıcı bilgisiyle aynı biçimde metindir ("Student" / "Admin").
/// </summary>
public record AdminUserDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    bool Suspended,
    DateTime? SuspendedUntil,
    int Reports,
    int Documents,
    int Shares,
    int RemovedContents,
    DateTime CreatedAt,
    DateTime? LastLoginAt);

/// <summary>Yönetici işlem kaydı (admin_actions). Action: 1 içerik kaldırma, 2 şikâyet reddi, 3 askıya alma, 4 askıyı kaldırma.</summary>
public record AuditEntryDto(
    Guid Id,
    AdminActionType Action,
    string Title,
    string Detail,
    string Admin,
    string TargetType,
    Guid TargetId,
    string? Reason,
    DateTime CreatedAt);

/// <summary>Kullanıcının kendi paylaşımları ("Paylaşımlarım").</summary>
public record MyShareDto(
    Guid ShareId,
    SharedContentType ContentType,
    Guid ContentId,
    string Title,
    PrivacyLevel Privacy,
    Guid? GroupId,
    string? GroupName,
    bool UnderReview,
    bool Removed,
    DateTime CreatedAt);

/// <summary>Profil sayaçları.</summary>
public record ProfileStatsDto(int Shares, int Friends, int Groups);
