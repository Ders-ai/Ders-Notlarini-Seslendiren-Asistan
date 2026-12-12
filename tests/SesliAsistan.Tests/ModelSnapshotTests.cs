using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SesliAsistan.DataAccess.Context;

namespace SesliAsistan.Tests;

/// <summary>
/// Migration'ların kod modeliyle uyumu. Snapshot modelden farklıysa API geliştirme ortamında açılırken
/// (MigrateAsync) "bekleyen model değişikliği" hatası verir; bu test o durumu veritabanı gerektirmeden yakalar.
/// </summary>
public class ModelSnapshotTests
{
    private static AppDbContext CreateNpgsqlContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=snapshot_kontrol;Username=test;Password=test")
            .Options);

    [Fact]
    public void TabloSayisi_VeritabaniBelgesiyleAyni()
    {
        using var db = CreateNpgsqlContext();
        var tablolar = db.Model.GetEntityTypes().Select(e => e.GetTableName()).Where(t => t is not null).Distinct().Count();

        var belge = File.ReadAllText(Path.Combine(
            Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(YapayZekaEntegrasyonTests.AyarDosyasi())))!,
            "docs", "04-veritabani.md"));
        belge.Should().Contain($"**{tablolar} tablo**", "docs/04-veritabani.md'deki tablo sayısı modelle aynı olmalı");
    }

    [Fact]
    public void ModelSnapshot_KodModeliyleBirebirAyni_BekleyenDegisiklikYok()
    {
        using var db = CreateNpgsqlContext();

        db.Database.HasPendingModelChanges().Should().BeFalse(
            "varlık veya konfigürasyon değiştiğinde migration ve AppDbContextModelSnapshot da güncellenmelidir");
    }

    [Fact]
    public void Migrations_TarihSirasiylaTanimliVeHafta7MigrationiMevcut()
    {
        using var db = CreateNpgsqlContext();

        var migrations = db.Database.GetMigrations().ToList();

        migrations.Should().BeInAscendingOrder(StringComparer.Ordinal);
        migrations.Should().Contain("20261209100000_Hafta7_PushNotificationsAndCardReview");
        migrations.Should().Contain("20261209210155_Hafta7_FlashcardCorrections");
        migrations.Should().Contain("20261212124353_Hafta8_FlashcardReviewStates");
    }
}
