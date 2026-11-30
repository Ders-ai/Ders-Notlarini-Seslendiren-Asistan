using DersAsistani.Business.Abstract;
using DersAsistani.Entities.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DersAsistani.API.Controllers;

[AllowAnonymous]
public class AuthController(IAuthService authService) : ApiControllerBase
{
    /// <summary>Yeni öğrenci hesabı oluşturur ve token döner.</summary>
    [HttpPost("register")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct) =>
        FromResult(await authService.RegisterAsync(request, ct));

    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct) =>
        FromResult(await authService.LoginAsync(request, ct));
}
