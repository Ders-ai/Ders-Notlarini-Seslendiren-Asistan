using Microsoft.EntityFrameworkCore;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

/// <summary>
/// FG-7: Grup içi sohbet ve gruba yapılan paylaşımlar. Her işlemde üyelik denetlenir; üye olmayana grup
/// "bulunamadı" (404) olarak görünür, böylece grubun varlığı da sızmaz.
/// </summary>
public class GroupMessageService : IGroupMessageService
{
    public const int MaxLength = 2000;
    public const int DefaultPageSize = 30;
    public const int MaxPageSize = 100;

    private readonly IStudyGroupRepository _groups;
    private readonly IGenericRepository<GroupMessage> _messages;
    private readonly ISharedContentRepository _shares;
    private readonly IUnitOfWork _uow;
    private readonly IGroupMessagePublisher _publisher;

    public GroupMessageService(
        IStudyGroupRepository groups,
        IGenericRepository<GroupMessage> messages,
        ISharedContentRepository shares,
        IUnitOfWork uow,
        IGroupMessagePublisher? publisher = null)
    {
        _groups = groups;
        _messages = messages;
        _shares = shares;
        _uow = uow;
        _publisher = publisher ?? NullGroupMessagePublisher.Instance;
    }

    public async Task<GroupMessagePageDto> GetMessagesAsync(Guid userId, Guid groupId, DateTime? before, int limit, CancellationToken ct = default)
    {
        await EnsureMemberAsync(groupId, userId, ct);
        var size = Math.Clamp(limit <= 0 ? DefaultPageSize : limit, 1, MaxPageSize);

        var query = _messages.Query().AsNoTracking().Include(m => m.Sender).Where(m => m.GroupId == groupId);
        if (before is DateTime b)
        {
            var cutoff = b.Kind == DateTimeKind.Utc ? b : b.ToUniversalTime();
            query = query.Where(m => m.CreatedAt < cutoff);
        }

        var page = await query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id).Take(size + 1).ToListAsync(ct);
        var hasMore = page.Count > size;
        var items = page.Take(size).Reverse().Select(ToDto).ToList();
        return new GroupMessagePageDto(items, hasMore);
    }

    public async Task<GroupMessageDto> SendAsync(Guid userId, Guid groupId, SendGroupMessageRequest request, CancellationToken ct = default)
    {
        var text = request.Text?.Trim() ?? string.Empty;
        if (text.Length == 0)
            throw new BusinessValidationException("Text", "Mesaj boş olamaz.");
        if (text.Length > MaxLength)
            throw new BusinessValidationException("Text", $"Mesaj en fazla {MaxLength} karakter olabilir.");

        var group = await EnsureMemberAsync(groupId, userId, ct);
        var message = new GroupMessage { GroupId = groupId, SenderId = userId, Text = text };
        await _messages.AddAsync(message, ct);
        await _uow.SaveChangesAsync(ct);

        var sender = group.Members.First(m => m.UserId == userId).User;
        var dto = new GroupMessageDto(message.Id, groupId, new UserSummaryDto(userId, sender?.FullName ?? "Öğrenci"), message.Text, message.CreatedAt);
        await _publisher.PublishAsync(group.Members.Select(m => m.UserId).ToList(), dto, ct);
        return dto;
    }

    public async Task DeleteAsync(Guid userId, Guid groupId, Guid messageId, CancellationToken ct = default)
    {
        var group = await EnsureMemberAsync(groupId, userId, ct);
        var message = await _messages.Query().FirstOrDefaultAsync(m => m.Id == messageId && m.GroupId == groupId, ct)
            ?? throw new NotFoundException("Mesaj bulunamadı.");
        if (message.SenderId != userId && group.OwnerId != userId)
            throw new ForbiddenAppException("Bu mesajı yalnızca gönderen ya da grup sahibi silebilir.");

        _messages.Remove(message);
        await _uow.SaveChangesAsync(ct);
        await _publisher.PublishDeletedAsync(group.Members.Select(m => m.UserId).ToList(), groupId, messageId, ct);
    }

    public async Task<IReadOnlyList<FeedItemDto>> GetSharesAsync(Guid userId, Guid groupId, CancellationToken ct = default)
    {
        await EnsureMemberAsync(groupId, userId, ct);
        var shares = await _shares.Query().AsNoTracking().Include(s => s.Owner)
            .Where(s => s.GroupId == groupId && s.Privacy == PrivacyLevel.Group && !s.IsRemoved && !s.IsUnderReview)
            .OrderByDescending(s => s.CreatedAt)
            .Take(MaxPageSize)
            .ToListAsync(ct);
        var counts = await _shares.GetItemCountsAsync(shares, ct);
        return shares.Select(s => new FeedItemDto(
            s.Id, s.ContentType, s.ContentId, s.Title,
            new UserSummaryDto(s.OwnerId, s.Owner?.FullName ?? "Öğrenci"),
            s.Privacy,
            counts.TryGetValue(s.ContentId, out var c) ? c : 0,
            s.CreatedAt)).ToList();
    }

    private async Task<StudyGroup> EnsureMemberAsync(Guid groupId, Guid userId, CancellationToken ct)
    {
        var group = await _groups.GetWithMembersAsync(groupId, ct);
        if (group is null || group.Members.All(m => m.UserId != userId))
            throw new NotFoundException("Çalışma grubu bulunamadı veya bu gruba üye değilsiniz.");
        return group;
    }

    private static GroupMessageDto ToDto(GroupMessage m) =>
        new(m.Id, m.GroupId, new UserSummaryDto(m.SenderId, m.Sender?.FullName ?? "Öğrenci"), m.Text, m.CreatedAt);
}

public sealed class NullGroupMessagePublisher : IGroupMessagePublisher
{
    public static readonly NullGroupMessagePublisher Instance = new();
    public Task PublishAsync(IReadOnlyCollection<Guid> memberIds, GroupMessageDto message, CancellationToken ct = default) => Task.CompletedTask;
    public Task PublishDeletedAsync(IReadOnlyCollection<Guid> memberIds, Guid groupId, Guid messageId, CancellationToken ct = default) => Task.CompletedTask;
}
