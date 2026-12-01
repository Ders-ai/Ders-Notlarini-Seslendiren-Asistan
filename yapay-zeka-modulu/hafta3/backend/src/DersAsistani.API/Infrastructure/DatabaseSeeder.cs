using DersAsistani.DataAccess.Configurations;
using DersAsistani.DataAccess.Context;
using DersAsistani.Entities.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DersAsistani.API.Infrastructure;

public static class DatabaseSeeder
{
    /// <summary>
    /// Geliştirme ortamında migration'ları uygular ve "Seed:AdminEmail / Seed:AdminPassword"
    /// tanımlıysa bir Admin kullanıcısı oluşturur.
    /// </summary>
    public static async Task MigrateAndSeedAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var email = app.Configuration["Seed:AdminEmail"]?.Trim().ToLowerInvariant();
        var password = app.Configuration["Seed:AdminPassword"];
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password) || await db.Users.AnyAsync(u => u.Email == email))
            return;

        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var admin = new User { FullName = "Sistem Yöneticisi", Email = email };
        admin.PasswordHash = hasher.HashPassword(admin, password);
        admin.UserRoles.Add(new UserRole { User = admin, RoleId = RoleConfiguration.AdminRoleId });
        admin.UserRoles.Add(new UserRole { User = admin, RoleId = RoleConfiguration.StudentRoleId });

        db.Users.Add(admin);
        await db.SaveChangesAsync();
        app.Logger.LogInformation("Admin kullanıcısı oluşturuldu: {Email}", email);
    }
}
