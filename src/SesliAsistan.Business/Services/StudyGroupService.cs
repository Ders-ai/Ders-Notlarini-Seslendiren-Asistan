using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Business.Services;

public class StudyGroupService : IStudyGroupService
{
    private readonly IStudyGroupRepository _groups;
    private readonly IGenericRepository<GroupMember> _members;
    private readonly IUserRepository _users;
    private readonly IUnitOfWork _uow;
    private readonly ILogger<StudyGroupService> _logger;
    private readonly ISharedContentRepository? _shares;

    public const int MaxMembersPerGroup = 30;

    public StudyGroupService(
        IStudyGroupRepository groups,
        IGenericRepository<GroupMember> members,
        IUserRepository users,
        IUnitOfWork uow,
        ILogger<StudyGroupService> logger,
        ISharedContentRepository? shares = null)
    {
        _groups = groups;
        _members = members;
        _users = users;
        _uow = uow;
        _logger = logger;
        _shares = shares;
    }

    public async Task<StudyGroupDetailDto> CreateGroupAsync(Guid userId, CreateGroupRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new BusinessValidationException("Name", "Grup adı boş olamaz.");

        var inviteCode = await GenerateUniqueInviteCodeAsync(ct);

        var group = new StudyGroup
        {
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            InviteCode = inviteCode,
            OwnerId = userId
        };

        group.Members.Add(new GroupMember
        {
            GroupId = group.Id,
            UserId = userId,
            Role = GroupRole.Owner
        });

        await _groups.AddAsync(group, ct);
        await _uow.SaveChangesAsync(ct);

        var owner = await _users.GetByIdAsync(userId, ct);
        var memberDtos = new List<GroupMemberDto>
        {
            new(userId, owner?.FullName ?? "Grup Yöneticisi", GroupRole.Owner, group.CreatedAt)
        };

        return new StudyGroupDetailDto(
            group.Id,
            group.Name,
            group.Description,
            group.InviteCode,
            group.OwnerId,
            true,
            memberDtos);
    }

    public async Task<StudyGroupDetailDto> JoinGroupAsync(Guid userId, JoinGroupRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.InviteCode))
            throw new BusinessValidationException("InviteCode", "Davet kodu boş olamaz.");

        var group = await _groups.GetByInviteCodeAsync(request.InviteCode.Trim().ToUpperInvariant(), ct);
        if (group is null)
            throw new NotFoundException("Geçersiz davet kodu veya grup bulunamadı.");

        // Maksimum üye kontrolü (en fazla 30 üye)
        if (group.Members.Count >= MaxMembersPerGroup)
            throw new BusinessValidationException(new Dictionary<string, string[]>
            {
                ["Members"] = [$"Grup maksimum üye kapasitesine ({MaxMembersPerGroup} üye) ulaşmıştır."]
            });

        if (group.Members.Any(m => m.UserId == userId))
            throw new ConflictException("Bu gruba zaten üyesiniz.");

        var newMember = new GroupMember
        {
            GroupId = group.Id,
            UserId = userId,
            Role = GroupRole.Member
        };

        await _members.AddAsync(newMember, ct);
        await _uow.SaveChangesAsync(ct);

        return await GetGroupAsync(userId, group.Id, ct);
    }

    public async Task<StudyGroupDetailDto> GetGroupAsync(Guid userId, Guid groupId, CancellationToken ct = default)
    {
        var group = await _groups.GetWithMembersAsync(groupId, ct);
        if (group is null || !group.Members.Any(m => m.UserId == userId))
            throw new NotFoundException("Çalışma grubu bulunamadı veya bu gruba üye değilsiniz.");

        var memberDtos = group.Members.Select(m => new GroupMemberDto(
            m.UserId,
            m.User?.FullName ?? "Öğrenci",
            m.Role,
            m.CreatedAt)).ToList();

        return new StudyGroupDetailDto(
            group.Id,
            group.Name,
            group.Description,
            group.InviteCode,
            group.OwnerId,
            group.OwnerId == userId,
            memberDtos);
    }

    public async Task RemoveMemberAsync(Guid currentUserId, Guid groupId, Guid memberId, CancellationToken ct = default)
    {
        var group = await _groups.GetWithMembersAsync(groupId, ct);
        if (group is null)
            throw new NotFoundException("Grup bulunamadı.");

        // Yalnızca grup sahibi başkasını çıkarabilir veya üye kendisi gruptan ayrılabilir
        if (group.OwnerId != currentUserId && currentUserId != memberId)
            throw new ForbiddenAppException("Gruptan üye çıkarma yetkiniz bulunmamaktadır.");

        var member = group.Members.FirstOrDefault(m => m.UserId == memberId);
        if (member is null)
            throw new NotFoundException("Üye grupta bulunamadı.");

        if (member.Role == GroupRole.Owner && currentUserId == memberId)
            throw new BusinessValidationException("Group", "Grup sahibi gruptan doğrudan ayrılamaz; önce grubu devretmeli veya silmelidir.");

        _members.Remove(member);
        await _uow.SaveChangesAsync(ct);
    }

    public async Task<StudyGroupDetailDto> RegenerateInviteCodeAsync(Guid currentUserId, Guid groupId, CancellationToken ct = default)
    {
        var group = await _groups.GetWithMembersAsync(groupId, ct);
        if (group is null || !group.Members.Any(m => m.UserId == currentUserId))
            throw new NotFoundException("Çalışma grubu bulunamadı veya bu gruba üye değilsiniz.");

        if (group.OwnerId != currentUserId)
            throw new ForbiddenAppException("Davet kodunu yalnızca grup sahibi yenileyebilir.");

        group.InviteCode = await GenerateUniqueInviteCodeAsync(ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Grup {GroupId} davet kodu yenilendi.", groupId);
        return await GetGroupAsync(currentUserId, groupId, ct);
    }

    public async Task DeleteGroupAsync(Guid currentUserId, Guid groupId, CancellationToken ct = default)
    {
        var group = await _groups.GetWithMembersAsync(groupId, ct);
        if (group is null || !group.Members.Any(m => m.UserId == currentUserId))
            throw new NotFoundException("Çalışma grubu bulunamadı veya bu gruba üye değilsiniz.");

        if (group.OwnerId != currentUserId)
            throw new ForbiddenAppException("Grubu yalnızca grup sahibi silebilir.");

        // Gruba yapılmış paylaşımlar başka kimseye açılmasın diye "Özel" düzeye çekilir
        if (_shares is not null)
        {
            var groupShares = await _shares.Query().Where(sc => sc.GroupId == groupId).ToListAsync(ct);
            foreach (var share in groupShares)
            {
                share.Privacy = PrivacyLevel.Private;
                share.GroupId = null;
            }
        }

        foreach (var member in group.Members.ToList())
            _members.Remove(member);

        _groups.Remove(group);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Grup {GroupId} sahibi tarafından silindi.", groupId);
    }

    /// <summary>8 karakterlik, tahmin edilmesi zor ve benzersiz davet kodu üretir.</summary>
    public async Task<IReadOnlyList<StudyGroupListItemDto>> GetMyGroupsAsync(Guid userId, CancellationToken ct = default)
    {
        var groups = await _groups.GetUserGroupsAsync(userId, ct);
        return groups
            .OrderBy(g => g.Name, StringComparer.Create(new System.Globalization.CultureInfo("tr-TR"), true))
            .Select(g => new StudyGroupListItemDto(
                g.Id,
                g.Name,
                g.Description,
                g.Members.Count,
                g.Members.First(m => m.UserId == userId).Role))
            .ToList();
    }

    private async Task<string> GenerateUniqueInviteCodeAsync(CancellationToken ct)
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            var code = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4));
            if (await _groups.GetByInviteCodeAsync(code, ct) is null)
                return code;
        }

        throw new ConflictException("Davet kodu üretilemedi, lütfen tekrar deneyin.");
    }
}
