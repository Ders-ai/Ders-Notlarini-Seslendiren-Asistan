using System.Net;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Services;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace SesliAsistan.Tests;

/// <summary>FG-7 (Hafta 7): Telefon bildirimleri, cihaz kaydı ve bildirim ayarları.</summary>
public class PushNotificationTests
{
    private const string TokenA = "ExponentPushToken[aaaaaaaaaaaaaaaaaaaaaa]";
    private const string TokenB = "ExponentPushToken[bbbbbbbbbbbbbbbbbbbbbb]";

    private static async Task<User> SeedUserAsync(AppDbContext db, string email, Action<User>? configure = null)
    {
        var user = new User { Email = email, FullName = email.Split('@')[0], PasswordHash = "h" };
        configure?.Invoke(user);
        await db.Users.AddAsync(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static DeviceService CreateDeviceService(AppDbContext db) =>
        new(new DeviceTokenRepository(db), new UnitOfWork(db));

    private static (NotificationService Service, PushNotificationQueue Queue, UserPresenceTracker Presence) CreateNotificationPipeline(AppDbContext db)
    {
        var queue = new PushNotificationQueue();
        var presence = new UserPresenceTracker();
        var dispatcher = new PushNotificationDispatcher(new UserRepository(db), new DeviceTokenRepository(db), presence, queue);
        var service = new NotificationService(
            new NotificationRepository(db), new UnitOfWork(db), NullLogger<NotificationService>.Instance, null, dispatcher);
        return (service, queue, presence);
    }

    private static List<PushMessage> Drain(PushNotificationQueue queue)
    {
        var list = new List<PushMessage>();
        while (queue.TryRead(out var m)) list.Add(m);
        return list;
    }

    // ---- Cihaz kaydı ----

    [Fact]
    public async Task RegisterDevice_AyniAnahtarBaskaHesaptanGelirse_KayitYeniHesabaGecer()
    {
        using var db = TestHelpers.CreateDb();
        var a = await SeedUserAsync(db, "a@uni.edu.tr");
        var b = await SeedUserAsync(db, "b@uni.edu.tr");
        var service = CreateDeviceService(db);

        var first = await service.RegisterAsync(a.Id, new RegisterDeviceRequest(TokenA, "Android"));
        var second = await service.RegisterAsync(b.Id, new RegisterDeviceRequest(TokenA, "android"));

        second.Id.Should().Be(first.Id);
        second.Platform.Should().Be("android");
        var device = await db.DeviceTokens.SingleAsync();
        device.UserId.Should().Be(b.Id);
    }

    [Theory]
    [InlineData("gecersiz-anahtar", "android")]
    [InlineData(TokenA, "windows")]
    [InlineData("", "ios")]
    public async Task RegisterDevice_GecersizAnahtarVeyaPlatform_BusinessValidationException(string token, string platform)
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "v@uni.edu.tr");

        var act = () => CreateDeviceService(db).RegisterAsync(user.Id, new RegisterDeviceRequest(token, platform));

        await act.Should().ThrowAsync<BusinessValidationException>();
    }

    [Fact]
    public async Task RemoveDevice_BaskaKullanicininCihazi_NotFoundSahibiSilebilir()
    {
        using var db = TestHelpers.CreateDb();
        var owner = await SeedUserAsync(db, "o@uni.edu.tr");
        var other = await SeedUserAsync(db, "x@uni.edu.tr");
        var service = CreateDeviceService(db);
        var device = await service.RegisterAsync(owner.Id, new RegisterDeviceRequest(TokenA, "ios"));

        var byOther = () => service.RemoveAsync(other.Id, device.Id);
        await byOther.Should().ThrowAsync<NotFoundException>();

        await service.RemoveAsync(owner.Id, device.Id);
        (await db.DeviceTokens.CountAsync()).Should().Be(0);
    }

    // ---- Bildirim ayarları ----

    [Fact]
    public async Task NotificationSettings_VarsayilanTumuAcikGuncellemeKalici()
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "s@uni.edu.tr");
        var service = new NotificationSettingsService(new UserRepository(db), new UnitOfWork(db));

        var defaults = await service.GetAsync(user.Id);
        defaults.Should().Be(new NotificationSettingsDto(true, true, true, true, true));

        await service.UpdateAsync(user.Id, new NotificationSettingsDto(false, true, false, true, true));

        var reloaded = await new NotificationSettingsService(new UserRepository(db), new UnitOfWork(db)).GetAsync(user.Id);
        reloaded.FriendRequests.Should().BeFalse();
        reloaded.QuizReady.Should().BeFalse();
        reloaded.GroupShares.Should().BeTrue();
    }

    [Fact]
    public async Task NotificationSettings_OlmayanKullanici_NotFound()
    {
        using var db = TestHelpers.CreateDb();
        var service = new NotificationSettingsService(new UserRepository(db), new UnitOfWork(db));

        var act = () => service.GetAsync(Guid.NewGuid());

        await act.Should().ThrowAsync<NotFoundException>();
    }

    // ---- Gönderim kuralları ----

    [Fact]
    public async Task Bildirim_BagliOlmayanKullanici_HerCihazinaTelefonBildirimiKuyruklanir()
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "p@uni.edu.tr");
        var devices = CreateDeviceService(db);
        await devices.RegisterAsync(user.Id, new RegisterDeviceRequest(TokenA, "android"));
        await devices.RegisterAsync(user.Id, new RegisterDeviceRequest(TokenB, "ios"));
        var (service, queue, _) = CreateNotificationPipeline(db);
        var quizId = Guid.NewGuid();

        await service.SendNotificationAsync(user.Id, NotificationType.QuizReady, "Testin Hazır", "Mesaj", targetId: quizId);

        var saved = await db.Notifications.SingleAsync();
        saved.Type.Should().Be(NotificationType.QuizReady);
        saved.TargetId.Should().Be(quizId);

        var pushes = Drain(queue);
        pushes.Select(p => p.Token).Should().BeEquivalentTo(new[] { TokenA, TokenB });
        pushes.Should().OnlyContain(p => p.Type == NotificationType.QuizReady && p.TargetId == quizId && p.NotificationId == saved.Id);
        pushes.Should().OnlyContain(p => p.Title == "Testin Hazır");
    }

    [Fact]
    public async Task Bildirim_UygulamayaBagliKullanici_TelefonBildirimiGonderilmez()
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "on@uni.edu.tr");
        await CreateDeviceService(db).RegisterAsync(user.Id, new RegisterDeviceRequest(TokenA, "android"));
        var (service, queue, presence) = CreateNotificationPipeline(db);
        presence.Connected(user.Id);

        await service.SendNotificationAsync(user.Id, NotificationType.GroupShare, "Gruba Yeni Paylaşım", "Mesaj");

        Drain(queue).Should().BeEmpty();
        (await db.Notifications.CountAsync()).Should().Be(1); // uygulama içi bildirim yine kaydedilir

        presence.Disconnected(user.Id);
        presence.IsOnline(user.Id).Should().BeFalse();
    }

    [Fact]
    public async Task Bildirim_TuruAyarlardaKapali_TelefonBildirimiGitmezGenelBildirimGider()
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "off@uni.edu.tr", u => u.NotifyFriendRequests = false);
        await CreateDeviceService(db).RegisterAsync(user.Id, new RegisterDeviceRequest(TokenA, "android"));
        var (service, queue, _) = CreateNotificationPipeline(db);

        await service.SendNotificationAsync(user.Id, NotificationType.FriendRequest, "Yeni Arkadaşlık İsteği", "Mesaj");
        Drain(queue).Should().BeEmpty();

        await service.SendNotificationAsync(user.Id, "Duyuru", "Genel bildirimler ayardan etkilenmez");
        Drain(queue).Should().ContainSingle();
    }

    [Fact]
    public async Task Bildirim_AskidakiKullanici_TelefonBildirimiGitmez()
    {
        using var db = TestHelpers.CreateDb();
        var user = await SeedUserAsync(db, "susp@uni.edu.tr", u => u.IsSuspended = true);
        await CreateDeviceService(db).RegisterAsync(user.Id, new RegisterDeviceRequest(TokenA, "android"));
        var (service, queue, _) = CreateNotificationPipeline(db);

        await service.SendNotificationAsync(user.Id, NotificationType.ReportResult, "Şikâyet", "Mesaj");

        Drain(queue).Should().BeEmpty();
    }

    [Fact]
    public void UserPresence_IkiCihazdanBagliKullanici_IkisiDeKopanaKadarCevrimici()
    {
        var presence = new UserPresenceTracker();
        var id = Guid.NewGuid();

        presence.Connected(id);
        presence.Connected(id);
        presence.Disconnected(id);
        presence.IsOnline(id).Should().BeTrue();

        presence.Disconnected(id);
        presence.IsOnline(id).Should().BeFalse();
    }

    // ---- Expo gönderimi ----

    private class ExpoHandler : HttpMessageHandler
    {
        public List<JsonElement[]> Requests { get; } = new();
        public string? LastAuthorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastAuthorization = request.Headers.Authorization?.ToString();
            var body = await request.Content!.ReadAsStringAsync(cancellationToken);
            var messages = JsonSerializer.Deserialize<JsonElement[]>(body)!;
            Requests.Add(messages);

            // İkinci mesaj her zaman "kayıtlı değil" hatası alır
            var tickets = messages.Select((m, i) => i == 1
                ? (object)new { status = "error", message = "kayıtlı değil", details = new { error = "DeviceNotRegistered" } }
                : new { status = "ok", id = Guid.NewGuid().ToString() });
            var json = JsonSerializer.Serialize(new { data = tickets });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
        }
    }

    private static ExpoPushSender CreateSender(ExpoHandler handler, ExpoPushOptions? options = null) =>
        new(new HttpClient(handler), MsOptions.Create(options ?? new ExpoPushOptions()), NullLogger<ExpoPushSender>.Instance);

    private static PushMessage Message(int i) =>
        new($"ExponentPushToken[cihaz{i:D4}]", "Başlık", NotificationType.GroupShare, Guid.NewGuid(), Guid.NewGuid());

    [Fact]
    public async Task ExpoSender_DeviceNotRegistered_AnahtarSilinmekUzereDoner()
    {
        var handler = new ExpoHandler();
        var sender = CreateSender(handler, new ExpoPushOptions { AccessToken = "expo-anahtari" });

        var result = await sender.SendAsync([Message(0), Message(1), Message(2)]);

        result.Sent.Should().Be(2);
        result.Failed.Should().Be(1);
        result.InvalidTokens.Should().Equal("ExponentPushToken[cihaz0001]");
        handler.LastAuthorization.Should().Be("Bearer expo-anahtari");

        var first = handler.Requests.Single()[0];
        first.GetProperty("to").GetString().Should().Be("ExponentPushToken[cihaz0000]");
        first.GetProperty("title").GetString().Should().Be("Başlık");
        first.GetProperty("data").GetProperty("type").GetString().Should().Be("GroupShare");
        first.TryGetProperty("body", out _).Should().BeFalse("bildirimde ders notu metni veya kişisel veri gönderilmez");
    }

    [Fact]
    public async Task ExpoSender_100denFazlaMesaj_TopluIsteklereBolunur()
    {
        var handler = new ExpoHandler();
        var sender = CreateSender(handler);

        var result = await sender.SendAsync(Enumerable.Range(0, 150).Select(Message).ToList());

        handler.Requests.Select(r => r.Length).Should().Equal(100, 50);
        result.Sent.Should().Be(148);
        handler.LastAuthorization.Should().BeNull();
    }

    [Fact]
    public async Task ExpoSender_Kapaliyken_IstekGonderilmez()
    {
        var handler = new ExpoHandler();
        var sender = CreateSender(handler, new ExpoPushOptions { Enabled = false });

        var result = await sender.SendAsync([Message(0)]);

        handler.Requests.Should().BeEmpty();
        result.Sent.Should().Be(0);
    }
}
