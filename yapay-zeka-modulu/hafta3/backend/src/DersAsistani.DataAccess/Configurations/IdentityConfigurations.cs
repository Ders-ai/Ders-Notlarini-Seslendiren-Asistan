using DersAsistani.Entities.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DersAsistani.DataAccess.Configurations;

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> b)
    {
        b.ToTable("users");
        b.Property(x => x.FullName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.HasIndex(x => x.Email).IsUnique();
        b.Property(x => x.PasswordHash).IsRequired();
    }
}

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    // Sabit Id'ler: migration'lar her ortamda aynı rol kayıtlarını üretsin diye.
    public static readonly Guid StudentRoleId = Guid.Parse("8f6a1a52-3c0e-4c55-9a43-6b0f4d1e0001");
    public static readonly Guid AdminRoleId = Guid.Parse("8f6a1a52-3c0e-4c55-9a43-6b0f4d1e0002");
    private static readonly DateTime SeedDate = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Role> b)
    {
        b.ToTable("roles");
        b.Property(x => x.Name).HasMaxLength(50).IsRequired();
        b.HasIndex(x => x.Name).IsUnique();
        b.HasData(
            new Role { Id = StudentRoleId, Name = RoleNames.Student, CreatedAt = SeedDate },
            new Role { Id = AdminRoleId, Name = RoleNames.Admin, CreatedAt = SeedDate });
    }
}

public class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> b)
    {
        b.ToTable("user_roles");
        b.HasKey(x => new { x.UserId, x.RoleId });
        b.HasOne(x => x.User).WithMany(u => u.UserRoles).HasForeignKey(x => x.UserId);
        b.HasOne(x => x.Role).WithMany(r => r.UserRoles).HasForeignKey(x => x.RoleId);
    }
}
