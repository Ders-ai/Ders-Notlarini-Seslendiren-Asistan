using DersAsistani.Business.Abstract;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DersAsistani.API.Controllers;

[Authorize]
public class UsersController(IUserService userService) : ApiControllerBase
{
    [HttpGet("me")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Me(CancellationToken ct) =>
        FromResult(await userService.GetProfileAsync(CurrentUserId, ct));

    /// <summary>RBAC örneği: yalnızca Admin rolü erişebilir (Yönetim Paneli).</summary>
    [HttpGet]
    [Authorize(Roles = RoleNames.Admin)]
    [ProducesResponseType<List<UserDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken ct) =>
        FromResult(await userService.ListAsync(ct));
}
