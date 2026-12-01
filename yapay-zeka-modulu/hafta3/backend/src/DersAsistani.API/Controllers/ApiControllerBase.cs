using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using DersAsistani.Core.Results;
using Microsoft.AspNetCore.Mvc;

namespace DersAsistani.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>JWT içindeki "sub" claim'inden giriş yapmış kullanıcının Id'si.</summary>
    protected Guid CurrentUserId =>
        Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    protected IActionResult FromResult(ServiceResult result) =>
        result.IsSuccess ? NoContent() : Problem(result);

    protected IActionResult FromResult<T>(ServiceResult<T> result) =>
        result.IsSuccess ? Ok(result.Data) : Problem(result);

    private ObjectResult Problem(ServiceResult result) =>
        Problem(detail: result.Error, statusCode: result.ErrorType switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status500InternalServerError
        });
}
