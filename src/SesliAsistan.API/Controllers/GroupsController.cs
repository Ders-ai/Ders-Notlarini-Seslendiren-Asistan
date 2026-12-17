using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SesliAsistan.API.Extensions;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Interfaces;

namespace SesliAsistan.API.Controllers;

/// <summary>FG-7: Çalışma grubu oluşturma, davet koduyla katılma, grup bilgisi, grup sohbeti ve grup paylaşımları.</summary>
[ApiController]
[Authorize(Policy = "StudentOrAdmin")]
[Produces("application/json")]
public class GroupsController : ControllerBase
{
    private readonly IStudyGroupService _groups;
    private readonly IGroupMessageService _messages;

    public GroupsController(IStudyGroupService groups, IGroupMessageService messages)
    {
        _groups = groups;
        _messages = messages;
    }

    /// <summary>Kullanıcının üye olduğu gruplar ("Gruplarım").</summary>
    [HttpGet("api/v1/groups")]
    [ProducesResponseType<IReadOnlyList<StudyGroupListItemDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<StudyGroupListItemDto>>> GetMyGroups(CancellationToken ct) =>
        Ok(await _groups.GetMyGroupsAsync(User.GetUserId(), ct));

    /// <summary>Grup sohbeti: mesajlar eskiden yeniye. Daha eski sayfa için before = ilk mesajın zamanı.</summary>
    [HttpGet("api/v1/groups/{id:guid}/messages")]
    [ProducesResponseType<GroupMessagePageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<GroupMessagePageDto>> GetMessages(
        Guid id, [FromQuery] DateTime? before, [FromQuery] int limit = 30, CancellationToken ct = default) =>
        Ok(await _messages.GetMessagesAsync(User.GetUserId(), id, before, limit, ct));

    /// <summary>Gruba mesaj gönderme; üyelere SignalR "groupMessage" olayıyla anında iletilir.</summary>
    [HttpPost("api/v1/groups/{id:guid}/messages")]
    [ProducesResponseType<GroupMessageDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SendMessage(Guid id, [FromBody] SendGroupMessageRequest request, CancellationToken ct)
    {
        var message = await _messages.SendAsync(User.GetUserId(), id, request, ct);
        return StatusCode(StatusCodes.Status201Created, message);
    }

    /// <summary>Mesajı silme (gönderen ya da grup sahibi).</summary>
    [HttpDelete("api/v1/groups/{id:guid}/messages/{messageId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteMessage(Guid id, Guid messageId, CancellationToken ct)
    {
        await _messages.DeleteAsync(User.GetUserId(), id, messageId, ct);
        return NoContent();
    }

    /// <summary>Gruba paylaşılan desteler, testler ve özetler (en yeni önce).</summary>
    [HttpGet("api/v1/groups/{id:guid}/shares")]
    [ProducesResponseType<IReadOnlyList<FeedItemDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<FeedItemDto>>> GetShares(Guid id, CancellationToken ct) =>
        Ok(await _messages.GetSharesAsync(User.GetUserId(), id, ct));

    /// <summary>Çalışma grubu oluşturma.</summary>
    [HttpPost("api/v1/groups")]
    [ProducesResponseType<StudyGroupDetailDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateGroupRequest request, CancellationToken ct)
    {
        var group = await _groups.CreateGroupAsync(User.GetUserId(), request, ct);
        return CreatedAtAction(nameof(GetGroup), new { id = group.Id }, group);
    }

    /// <summary>Davet koduyla gruba katılma.</summary>
    [HttpPost("api/v1/groups/join")]
    [ProducesResponseType<StudyGroupDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<StudyGroupDetailDto>> Join([FromBody] JoinGroupRequest request, CancellationToken ct) =>
        Ok(await _groups.JoinGroupAsync(User.GetUserId(), request, ct));

    /// <summary>Grup bilgisi, üyeler ve paylaşımlar.</summary>
    [HttpGet("api/v1/groups/{id:guid}")]
    [ProducesResponseType<StudyGroupDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudyGroupDetailDto>> GetGroup(Guid id, CancellationToken ct) =>
        Ok(await _groups.GetGroupAsync(User.GetUserId(), id, ct));

    /// <summary>Davet kodunu yenileme (yalnızca grup sahibi); eski kod geçersiz olur.</summary>
    [HttpPost("api/v1/groups/{id:guid}/invite-code")]
    [ProducesResponseType<StudyGroupDetailDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StudyGroupDetailDto>> RegenerateInviteCode(Guid id, CancellationToken ct) =>
        Ok(await _groups.RegenerateInviteCodeAsync(User.GetUserId(), id, ct));

    /// <summary>Grubu silme (yalnızca grup sahibi); gruba yapılan paylaşımlar "Özel" düzeye çekilir.</summary>
    [HttpDelete("api/v1/groups/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteGroup(Guid id, CancellationToken ct)
    {
        await _groups.DeleteGroupAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    /// <summary>Üyeyi gruptan çıkarma / ayrılma.</summary>
    [HttpDelete("api/v1/groups/{id:guid}/members/{memberId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RemoveMember(Guid id, Guid memberId, CancellationToken ct)
    {
        await _groups.RemoveMemberAsync(User.GetUserId(), id, memberId, ct);
        return NoContent();
    }
}
