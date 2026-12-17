using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Interfaces;
using SesliAsistan.Business.Services;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;
using Xunit;

namespace SesliAsistan.Tests;

/// <summary>FG-7: Grup sohbeti, grup paylaşımları ve "Gruplarım" listesi.</summary>
public class GroupMessageServiceTests
{
    private sealed class KayitYayinci : IGroupMessagePublisher
    {
        public readonly List<(IReadOnlyCollection<Guid> Uyeler, GroupMessageDto Mesaj)> Gonderilen = new();
        public readonly List<Guid> Silinen = new();

        public Task PublishAsync(IReadOnlyCollection<Guid> memberIds, GroupMessageDto message, CancellationToken ct = default)
        {
            Gonderilen.Add((memberIds, message));
            return Task.CompletedTask;
        }

        public Task PublishDeletedAsync(IReadOnlyCollection<Guid> memberIds, Guid groupId, Guid messageId, CancellationToken ct = default)
        {
            Silinen.Add(messageId);
            return Task.CompletedTask;
        }
    }

    private static GroupMessageService Mesajlar(AppDbContext db, IGroupMessagePublisher? yayinci = null) =>
        new(new StudyGroupRepository(db), new GenericRepository<GroupMessage>(db), new SharedContentRepository(db), new UnitOfWork(db), yayinci);

    private static StudyGroupService Gruplar(AppDbContext db) =>
        new(new StudyGroupRepository(db), new GenericRepository<GroupMember>(db), new UserRepository(db), new UnitOfWork(db), NullLogger<StudyGroupService>.Instance);

    /// <summary>Sahip + bir üye içeren grup ve grupta olmayan bir kullanıcı.</summary>
    private static async Task<(User Sahip, User Uye, User Yabanci, Guid GrupId)> Kur(AppDbContext db)
    {
        var sahip = new User { Email = "sahip@uni.edu.tr", FullName = "Dilara E.", PasswordHash = "h" };
        var uye = new User { Email = "uye@uni.edu.tr", FullName = "Yunus D.", PasswordHash = "h" };
        var yabanci = new User { Email = "yabanci@uni.edu.tr", FullName = "Yabancı", PasswordHash = "h" };
        await db.Users.AddRangeAsync(sahip, uye, yabanci);
        await db.SaveChangesAsync();

        var grup = await Gruplar(db).CreateGroupAsync(sahip.Id, new CreateGroupRequest("Veri Yapıları"));
        await Gruplar(db).JoinGroupAsync(uye.Id, new JoinGroupRequest(grup.InviteCode));
        return (sahip, uye, yabanci, grup.Id);
    }

    [Fact]
    public async Task SendAsync_MesajiKaydederVeButunUyelereAnindaIletir()
    {
        using var db = TestHelpers.CreateDb();
        var (sahip, uye, _, grupId) = await Kur(db);
        var yayinci = new KayitYayinci();

        var mesaj = await Mesajlar(db, yayinci).SendAsync(uye.Id, grupId, new SendGroupMessageRequest("  Yarın 3. bölümü çalışalım mı?  "));

        mesaj.Text.Should().Be("Yarın 3. bölümü çalışalım mı?");
        mesaj.Sender.Should().Be(new UserSummaryDto(uye.Id, "Yunus D."));
        db.GroupMessages.Should().ContainSingle();
        yayinci.Gonderilen.Should().ContainSingle();
        yayinci.Gonderilen[0].Uyeler.Should().BeEquivalentTo(new[] { sahip.Id, uye.Id });
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task SendAsync_BosMesaj_DogrulamaHatasi(string metin)
    {
        using var db = TestHelpers.CreateDb();
        var (sahip, _, _, grupId) = await Kur(db);

        var act = () => Mesajlar(db).SendAsync(sahip.Id, grupId, new SendGroupMessageRequest(metin));

        await act.Should().ThrowAsync<BusinessValidationException>();
    }

    [Fact]
    public async Task SendAsync_CokUzunMesaj_DogrulamaHatasi()
    {
        using var db = TestHelpers.CreateDb();
        var (sahip, _, _, grupId) = await Kur(db);

        var act = () => Mesajlar(db).SendAsync(sahip.Id, grupId, new SendGroupMessageRequest(new string('a', GroupMessageService.MaxLength + 1)));

        await act.Should().ThrowAsync<BusinessValidationException>();
    }

    [Fact]
    public async Task UyeOlmayan_MesajlariGoremez_VeGonderemez()
    {
        using var db = TestHelpers.CreateDb();
        var (_, _, yabanci, grupId) = await Kur(db);
        var servis = Mesajlar(db);

        await servis.Invoking(s => s.GetMessagesAsync(yabanci.Id, grupId, null, 30)).Should().ThrowAsync<NotFoundException>();
        await servis.Invoking(s => s.SendAsync(yabanci.Id, grupId, new SendGroupMessageRequest("Merhaba"))).Should().ThrowAsync<NotFoundException>();
        await servis.Invoking(s => s.GetSharesAsync(yabanci.Id, grupId)).Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task GetMessagesAsync_EskidenYeniyeSiralar_VeEskiSayfayiGetirir()
    {
        using var db = TestHelpers.CreateDb();
        var (sahip, uye, _, grupId) = await Kur(db);
        var t0 = new DateTime(2026, 12, 17, 9, 0, 0, DateTimeKind.Utc);
        for (var i = 0; i < 5; i++)
            await db.GroupMessages.AddAsync(new GroupMessage { GroupId = grupId, SenderId = i % 2 == 0 ? sahip.Id : uye.Id, Text = $"m{i}", CreatedAt = t0.AddMinutes(i) });
        await db.SaveChangesAsync();
        // Kayıt sırasında CreatedAt "şimdi" olarak atanır; sıralamayı sınamak için zamanları sabitle
        var kayitlar = db.GroupMessages.ToList().OrderBy(m => m.Text).ToList();
        for (var i = 0; i < kayitlar.Count; i++) kayitlar[i].CreatedAt = t0.AddMinutes(i);
        await db.SaveChangesAsync();

        var son = await Mesajlar(db).GetMessagesAsync(uye.Id, grupId, null, 3);
        son.Items.Select(m => m.Text).Should().Equal("m2", "m3", "m4");
        son.HasMore.Should().BeTrue();

        var onceki = await Mesajlar(db).GetMessagesAsync(uye.Id, grupId, son.Items[0].CreatedAt, 3);
        onceki.Items.Select(m => m.Text).Should().Equal("m0", "m1");
        onceki.HasMore.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteAsync_GonderenVeGrupSahibiSilebilir_DigerUyeSilemez()
    {
        using var db = TestHelpers.CreateDb();
        var (sahip, uye, _, grupId) = await Kur(db);
        var yayinci = new KayitYayinci();
        var servis = Mesajlar(db, yayinci);

        var sahibinMesaji = await servis.SendAsync(sahip.Id, grupId, new SendGroupMessageRequest("Duyuru"));
        await servis.Invoking(s => s.DeleteAsync(uye.Id, grupId, sahibinMesaji.Id)).Should().ThrowAsync<ForbiddenAppException>();

        var uyeninMesaji = await servis.SendAsync(uye.Id, grupId, new SendGroupMessageRequest("Selam"));
        await servis.DeleteAsync(uye.Id, grupId, uyeninMesaji.Id);   // kendi mesajı
        await servis.DeleteAsync(sahip.Id, grupId, sahibinMesaji.Id); // grup sahibi

        db.GroupMessages.Should().BeEmpty();
        yayinci.Silinen.Should().Equal(uyeninMesaji.Id, sahibinMesaji.Id);
    }

    [Fact]
    public async Task GetSharesAsync_YalnizcaBuGrubaYapilanVeKaldirilmamisPaylasimlariDondurur()
    {
        using var db = TestHelpers.CreateDb();
        var (sahip, uye, _, grupId) = await Kur(db);
        var baskaGrup = await Gruplar(db).CreateGroupAsync(sahip.Id, new CreateGroupRequest("Başka grup"));
        await db.SharedContents.AddRangeAsync(
            new SharedContent { OwnerId = uye.Id, Title = "İkili Arama Ağaçları", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Group, GroupId = grupId },
            new SharedContent { OwnerId = sahip.Id, Title = "Kaldırılmış", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Group, GroupId = grupId, IsRemoved = true },
            new SharedContent { OwnerId = sahip.Id, Title = "Başka grubun", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Group, GroupId = baskaGrup.Id },
            new SharedContent { OwnerId = sahip.Id, Title = "Herkese açık", ContentType = SharedContentType.Summary, ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Public });
        await db.SaveChangesAsync();

        var paylasimlar = await Mesajlar(db).GetSharesAsync(sahip.Id, grupId);

        paylasimlar.Should().ContainSingle();
        paylasimlar[0].Title.Should().Be("İkili Arama Ağaçları");
        paylasimlar[0].Owner.DisplayName.Should().Be("Yunus D.");
    }

    [Fact]
    public async Task GetMyGroupsAsync_UyeOlunanGruplariRolVeUyeSayisiyla_Dondurur()
    {
        using var db = TestHelpers.CreateDb();
        var (sahip, uye, yabanci, _) = await Kur(db);
        await Gruplar(db).CreateGroupAsync(yabanci.Id, new CreateGroupRequest("Algoritmalar"));

        var uyeninGruplari = await Gruplar(db).GetMyGroupsAsync(uye.Id);
        uyeninGruplari.Should().ContainSingle();
        uyeninGruplari[0].Name.Should().Be("Veri Yapıları");
        uyeninGruplari[0].MemberCount.Should().Be(2);
        uyeninGruplari[0].MyRole.Should().Be(GroupRole.Member);

        (await Gruplar(db).GetMyGroupsAsync(sahip.Id)).Single().MyRole.Should().Be(GroupRole.Owner);
    }
}
