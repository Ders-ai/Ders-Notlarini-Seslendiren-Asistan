using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SesliAsistan.Business.DTOs.Auth;
using SesliAsistan.Business.Exceptions;

namespace SesliAsistan.Tests;

/// <summary>FG-8: Yönetici tarafından askıya alınan kullanıcının giriş ve oturum yenileme davranışı.</summary>
public class SuspensionTests
{
    private static readonly RegisterRequest Register = new("aski@firat.edu.tr", "Guclu1234", "Askı Testi");
    private static readonly LoginRequest Login = new("aski@firat.edu.tr", "Guclu1234");

    [Fact]
    public async Task Login_AskidakiKullanici_ForbiddenAppExceptionFirlatir()
    {
        await using var db = TestHelpers.CreateDb();
        var sut = TestHelpers.CreateAuthService(db);
        await sut.RegisterAsync(Register, null);

        var user = await db.Users.SingleAsync();
        user.IsSuspended = true;
        user.SuspensionExpiresAt = DateTime.UtcNow.AddDays(3);
        await db.SaveChangesAsync();

        var act = () => sut.LoginAsync(Login, null);

        (await act.Should().ThrowAsync<ForbiddenAppException>())
            .Which.Message.Should().Contain("askıya alınmıştır");
    }

    [Fact]
    public async Task Login_AskiSuresiDolmus_GirisYapilirVeAskiKaldirilir()
    {
        await using var db = TestHelpers.CreateDb();
        var sut = TestHelpers.CreateAuthService(db);
        await sut.RegisterAsync(Register, null);

        var user = await db.Users.SingleAsync();
        user.IsSuspended = true;
        user.SuspensionExpiresAt = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();

        var result = await sut.LoginAsync(Login, null);

        result.AccessToken.Should().NotBeNullOrWhiteSpace();
        var reloaded = await db.Users.SingleAsync();
        reloaded.IsSuspended.Should().BeFalse();
        reloaded.SuspensionExpiresAt.Should().BeNull();
    }

    [Fact]
    public async Task Refresh_AskidakiKullanici_UnauthorizedAppExceptionFirlatir()
    {
        await using var db = TestHelpers.CreateDb();
        var sut = TestHelpers.CreateAuthService(db);
        var registered = await sut.RegisterAsync(Register, null);

        var user = await db.Users.SingleAsync();
        user.IsSuspended = true;
        user.SuspensionExpiresAt = null; // süresiz askı
        await db.SaveChangesAsync();

        var act = () => sut.RefreshAsync(registered.RefreshToken, null);

        await act.Should().ThrowAsync<UnauthorizedAppException>();
    }
}
