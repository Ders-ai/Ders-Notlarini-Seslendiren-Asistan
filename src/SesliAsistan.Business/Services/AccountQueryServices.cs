using Microsoft.EntityFrameworkCore;
using SesliAsistan.Business.DTOs.Documents;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

/// <summary>FG-7: Kullanıcının kendi paylaşımları ("Paylaşımlarım") ve profil sayaçları.</summary>
public class ProfileQueryService : IProfileQueryService
{
    private readonly IGenericRepository<SharedContent> _shares;
    private readonly IGenericRepository<Friendship> _friendships;
    private readonly IGenericRepository<GroupMember> _members;

    public ProfileQueryService(
        IGenericRepository<SharedContent> shares,
        IGenericRepository<Friendship> friendships,
        IGenericRepository<GroupMember> members)
    {
        _shares = shares;
        _friendships = friendships;
        _members = members;
    }

    public async Task<IReadOnlyList<MyShareDto>> GetMySharesAsync(Guid userId, CancellationToken ct = default) =>
        await _shares.Query().AsNoTracking()
            .Where(s => s.OwnerId == userId)
            .OrderByDescending(s => s.CreatedAt)
            .Select(s => new MyShareDto(
                s.Id, s.ContentType, s.ContentId, s.Title, s.Privacy, s.GroupId,
                s.Group != null ? s.Group.Name : null,
                s.IsUnderReview, s.IsRemoved, s.CreatedAt))
            .ToListAsync(ct);

    public async Task<ProfileStatsDto> GetStatsAsync(Guid userId, CancellationToken ct = default)
    {
        var shares = await _shares.Query().CountAsync(s => s.OwnerId == userId && !s.IsRemoved, ct);
        var friends = await _friendships.Query().CountAsync(f =>
            f.Status == FriendshipStatus.Accepted && (f.RequesterId == userId || f.AddresseeId == userId), ct);
        var groups = await _members.Query().CountAsync(m => m.UserId == userId, ct);
        return new ProfileStatsDto(shares, friends, groups);
    }
}

/// <summary>FG-8: Yönetim paneli için kullanıcı listesi, kullanıcı ayrıntısı ve denetim kaydı (salt okunur).</summary>
public class AdminQueryService : IAdminQueryService
{
    public const int MaxPageSize = 100;
    public const int MaxAuditEntries = 200;

    private readonly IUserRepository _users;
    private readonly IGenericRepository<Document> _documents;
    private readonly IGenericRepository<SharedContent> _shares;
    private readonly IGenericRepository<ContentReport> _reports;
    private readonly IAdminActionRepository _actions;

    public AdminQueryService(
        IUserRepository users,
        IGenericRepository<Document> documents,
        IGenericRepository<SharedContent> shares,
        IGenericRepository<ContentReport> reports,
        IAdminActionRepository actions)
    {
        _users = users;
        _documents = documents;
        _shares = shares;
        _reports = reports;
        _actions = actions;
    }

    public async Task<PagedResult<AdminUserDto>> GetUsersAsync(string? search, int page, int pageSize, CancellationToken ct = default)
    {
        if (page < 1) page = 1;
        pageSize = Math.Clamp(pageSize, 1, MaxPageSize);

        var query = _users.Query().AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            query = query.Where(u => u.FullName.ToLower().Contains(q) || u.Email.ToLower().Contains(q));
        }

        var total = await query.CountAsync(ct);
        var items = await Project(query.OrderByDescending(u => u.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize))
            .ToListAsync(ct);
        return new PagedResult<AdminUserDto>(items.Select(ToDto).ToList(), page, pageSize, total);
    }

    public async Task<AdminUserDto> GetUserAsync(Guid userId, CancellationToken ct = default)
    {
        var row = await Project(_users.Query().AsNoTracking().Where(u => u.Id == userId)).FirstOrDefaultAsync(ct)
                  ?? throw new NotFoundException("Kullanıcı bulunamadı.");
        return ToDto(row);
    }

    public async Task<IReadOnlyList<AuditEntryDto>> GetAuditAsync(int limit, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, MaxAuditEntries);
        var rows = await _actions.Query().AsNoTracking()
            .OrderByDescending(a => a.CreatedAt)
            .Take(limit)
            .Select(a => new { a.Id, a.ActionType, a.TargetType, a.TargetId, a.Reason, a.CreatedAt, AdminName = a.Admin.FullName })
            .ToListAsync(ct);

        // Hedeflerin adları tek sorguda: kaldırılan/şikâyet edilen içeriğin başlığı ya da kullanıcının adı
        var targetIds = rows.Select(r => r.TargetId).Distinct().ToList();
        var shareTitles = await _shares.Query().AsNoTracking().Where(s => targetIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, s => s.Title, ct);
        var userNames = await _users.Query().IgnoreQueryFilters().AsNoTracking().Where(u => targetIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

        return rows.Select(r => new AuditEntryDto(
            r.Id,
            r.ActionType,
            Title(r.ActionType),
            shareTitles.GetValueOrDefault(r.TargetId) ?? userNames.GetValueOrDefault(r.TargetId) ?? "Silinmiş kayıt",
            r.AdminName,
            r.TargetType,
            r.TargetId,
            r.Reason,
            r.CreatedAt)).ToList();
    }

    private static string Title(AdminActionType type) => type switch
    {
        AdminActionType.RemoveContent => "İçerik kaldırıldı",
        AdminActionType.DismissReport => "Şikâyet reddedildi",
        AdminActionType.SuspendUser => "Kullanıcı askıya alındı",
        AdminActionType.UnsuspendUser => "Kullanıcının askısı kaldırıldı",
        _ => "Yönetici işlemi"
    };

    private sealed record UserRow(
        Guid Id, string FullName, string Email, UserRole Role, bool IsSuspended, DateTime? SuspensionExpiresAt,
        int Reports, int Documents, int Shares, int RemovedContents, DateTime CreatedAt, DateTime? LastLoginAt);

    /// <summary>Sayaçlar alt sorgularla tek SQL'de hesaplanır (kullanıcı başına ayrı sorgu yapılmaz).</summary>
    private IQueryable<UserRow> Project(IQueryable<User> users) =>
        users.Select(u => new UserRow(
            u.Id, u.FullName, u.Email, u.Role, u.IsSuspended, u.SuspensionExpiresAt,
            _reports.Query().Count(r => r.SharedContent.OwnerId == u.Id),
            _documents.Query().Count(d => d.OwnerId == u.Id),
            _shares.Query().Count(s => s.OwnerId == u.Id),
            _shares.Query().Count(s => s.OwnerId == u.Id && s.IsRemoved),
            u.CreatedAt,
            u.LastLoginAt));

    private static AdminUserDto ToDto(UserRow r)
    {
        var suspended = r.IsSuspended && (r.SuspensionExpiresAt is null || r.SuspensionExpiresAt > DateTime.UtcNow);
        return new AdminUserDto(r.Id, r.FullName, r.Email, r.Role.ToString(), suspended, suspended ? r.SuspensionExpiresAt : null,
            r.Reports, r.Documents, r.Shares, r.RemovedContents, r.CreatedAt, r.LastLoginAt);
    }
}
