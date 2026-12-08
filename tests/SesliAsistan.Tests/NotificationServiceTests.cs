using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Services;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;

namespace SesliAsistan.Tests;

/// <summary>FG-7: Bildirimlerin kaydedilmesi ve SignalR ile anlık iletimi.</summary>
public class NotificationServiceTests
{
    internal class RecordingPublisher : INotificationPublisher
    {
        public List<(Guid UserId, NotificationDto Notification)> Sent { get; } = new();
        public bool Fail { get; set; }

        public Task PublishAsync(Guid userId, NotificationDto notification, CancellationToken ct = default)
        {
            if (Fail) throw new InvalidOperationException("Bağlantı yok");
            Sent.Add((userId, notification));
            return Task.CompletedTask;
        }
    }

    internal static NotificationService CreateService(AppDbContext db, INotificationPublisher? publisher = null) =>
        new(new NotificationRepository(db), new UnitOfWork(db), NullLogger<NotificationService>.Instance, publisher);

    private static async Task<User> SeedUserAsync(AppDbContext db, string email)
    {
        var user = new User { Email = email, FullName = email, PasswordHash = "h" };
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task SendNotificationAsync_KaydedilirVeAnlikIletilir()
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "bildirim@uni.edu.tr");
        var publisher = new RecordingPublisher();

        await CreateService(db, publisher).SendNotificationAsync(user.Id, "Başlık", "Mesaj");

        var saved = await db.Notifications.SingleAsync();
        publisher.Sent.Should().ContainSingle();
        publisher.Sent[0].UserId.Should().Be(user.Id);
        publisher.Sent[0].Notification.Id.Should().Be(saved.Id);
        publisher.Sent[0].Notification.IsRead.Should().BeFalse();
    }

    [Fact]
    public async Task SendNotificationAsync_AnlikIletimHataVerse_BildirimKaybolmaz()
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "kopuk@uni.edu.tr");
        var publisher = new RecordingPublisher { Fail = true };

        var act = () => CreateService(db, publisher).SendNotificationAsync(user.Id, "Başlık", "Mesaj");

        await act.Should().NotThrowAsync();
        (await db.Notifications.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task SendNotificationsAsync_TekrarEdenKullaniciya_TekBildirimGider()
    {
        using var db = TestHelpers.CreateDb();
        var a = await SeedUserAsync(db, "a@uni.edu.tr");
        var b = await SeedUserAsync(db, "b@uni.edu.tr");
        var publisher = new RecordingPublisher();

        await CreateService(db, publisher).SendNotificationsAsync([a.Id, b.Id, a.Id], "Grup", "Yeni paylaşım");

        (await db.Notifications.CountAsync()).Should().Be(2);
        publisher.Sent.Select(x => x.UserId).Should().BeEquivalentTo(new[] { a.Id, b.Id });
    }
}
