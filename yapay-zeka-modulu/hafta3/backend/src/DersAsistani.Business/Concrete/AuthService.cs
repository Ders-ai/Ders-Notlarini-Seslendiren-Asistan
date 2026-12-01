using DersAsistani.Business.Abstract;
using DersAsistani.Core.DataAccess;
using DersAsistani.Core.Results;
using DersAsistani.DataAccess.Repositories.Abstract;
using DersAsistani.Entities.Dtos;
using DersAsistani.Entities.Identity;
using Microsoft.AspNetCore.Identity;

namespace DersAsistani.Business.Concrete;

public class AuthService(
    IUserRepository users,
    IRoleRepository roles,
    IUnitOfWork unitOfWork,
    ITokenService tokenService,
    IPasswordHasher<User> passwordHasher) : IAuthService
{
    public async Task<ServiceResult<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await users.AnyAsync(u => u.Email == email, ct))
            return ServiceResult<AuthResponse>.Fail(ErrorType.Conflict, "Bu e-posta adresiyle kayıtlı bir hesap var.");

        var studentRole = await roles.GetAsync(r => r.Name == RoleNames.Student, ct)
            ?? throw new InvalidOperationException("Student rolü veritabanında yok. Migration'ları uygulayın.");

        var user = new User { FullName = request.FullName.Trim(), Email = email };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        user.UserRoles.Add(new UserRole { User = user, RoleId = studentRole.Id });

        await users.AddAsync(user, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<AuthResponse>.Ok(BuildResponse(user, [RoleNames.Student]));
    }

    public async Task<ServiceResult<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await users.GetByEmailWithRolesAsync(email, ct);

        // Kullanıcının var olup olmadığını sızdırmamak için iki durumda da aynı mesaj.
        if (user is null || !user.IsActive)
            return ServiceResult<AuthResponse>.Fail(ErrorType.Unauthorized, "E-posta veya şifre hatalı.");

        var verification = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
            return ServiceResult<AuthResponse>.Fail(ErrorType.Unauthorized, "E-posta veya şifre hatalı.");

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        user.LastLoginAt = DateTime.UtcNow;
        await unitOfWork.SaveChangesAsync(ct);

        var roleNames = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        return ServiceResult<AuthResponse>.Ok(BuildResponse(user, roleNames));
    }

    private AuthResponse BuildResponse(User user, IReadOnlyList<string> roleNames)
    {
        var (token, expiresAt) = tokenService.CreateAccessToken(user, roleNames);
        return new AuthResponse(token, expiresAt, new UserDto(user.Id, user.FullName, user.Email, roleNames));
    }
}
