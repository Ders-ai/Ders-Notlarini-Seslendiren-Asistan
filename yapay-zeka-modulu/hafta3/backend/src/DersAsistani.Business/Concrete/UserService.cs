using DersAsistani.Business.Abstract;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Identity;

namespace DersAsistani.Business.Concrete;

public class UserService(IUserRepository users) : IUserService
{
    public async Task<ServiceResult<UserDto>> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await users.GetByIdWithRolesAsync(userId, ct);
        return user is null
            ? ServiceResult<UserDto>.Fail(ErrorType.NotFound, "Kullanıcı bulunamadı.")
            : ServiceResult<UserDto>.Ok(ToDto(user));
    }

    public async Task<ServiceResult<List<UserDto>>> ListAsync(CancellationToken ct = default)
    {
        var list = await users.ListWithRolesAsync(ct);
        return ServiceResult<List<UserDto>>.Ok(list.Select(ToDto).ToList());
    }

    private static UserDto ToDto(User u) =>
        new(u.Id, u.FullName, u.Email, u.UserRoles.Select(ur => ur.Role.Name).ToList());
}
