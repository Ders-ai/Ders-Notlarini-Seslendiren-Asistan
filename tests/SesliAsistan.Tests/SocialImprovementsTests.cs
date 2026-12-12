using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.DTOs.Learning;
using SesliAsistan.Business.DTOs.Social;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Services;
using SesliAsistan.Business.Speech;
using SesliAsistan.DataAccess.Context;
using SesliAsistan.DataAccess.Repositories;
using SesliAsistan.Entities.Entities;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Tests;

/// <summary>
/// FG-7 / FG-8 eksiklerinin testleri: grup paylaşım bildirimi, paylaşılan içeriğe erişim, davet kodu yenileme,
/// grup silme, reddedilen arkadaşlık isteğinin yeniden gönderilmesi ve moderasyon kararları.
/// </summary>
public class SocialImprovementsTests
{
    internal static ShareService CreateShareService(AppDbContext db) =>
        new(
            new SharedContentRepository(db),
            new ShareAccessHandler(new UserRepository(db), new FriendshipRepository(db), new StudyGroupRepository(db)),
            new SummaryRepository(db),
            new FlashcardDeckRepository(db),
            new QuizRepository(db),
            new StudyGroupRepository(db),
            new UserRepository(db),
            NotificationServiceTests.CreateService(db),
            new UnitOfWork(db),
            NullLogger<ShareService>.Instance);

    private static StudyGroupService CreateGroupService(AppDbContext db) =>
        new(
            new StudyGroupRepository(db),
            new GenericRepository<GroupMember>(db),
            new UserRepository(db),
            new UnitOfWork(db),
            NullLogger<StudyGroupService>.Instance,
            new SharedContentRepository(db));

    private static FriendshipService CreateFriendshipService(AppDbContext db) =>
        new(
            new FriendshipRepository(db),
            new UserRepository(db),
            NotificationServiceTests.CreateService(db),
            new UnitOfWork(db),
            NullLogger<FriendshipService>.Instance);

    private static ModerationService CreateModerationService(AppDbContext db) =>
        new(
            new ContentReportRepository(db),
            new SharedContentRepository(db),
            new UserRepository(db),
            new RefreshTokenRepository(db),
            new AdminActionRepository(db),
            new DocumentRepository(db),
            new AudioAssetRepository(db),
            new QuizRepository(db),
            new UnitOfWork(db),
            NullLogger<ModerationService>.Instance,
            NotificationServiceTests.CreateService(db));

    private static QuizService CreateQuizService(AppDbContext db) =>
        new(
            new QuizRepository(db),
            new GenericRepository<QuizQuestion>(db),
            new QuizAttemptRepository(db),
            new DocumentRepository(db),
            new GenericRepository<DocumentSection>(db),
            new MockQuizGenerator(),
            new UnitOfWork(db),
            NullLogger<QuizService>.Instance,
            queue: null,
            sharedAccess: TestHelpers.CreateSharedAccess(db));

    private static User NewUser(string email, UserRole role = UserRole.Student) =>
        new() { Email = email, FullName = email.Split('@')[0], PasswordHash = "h", Role = role };

    // ---- Grup paylaşım bildirimi ----

    [Fact]
    public async Task CreateShare_GrupDuzeyindePaylasim_DigerUyelereBildirimGider()
    {
        using var db = TestHelpers.CreateDb();
        var owner = NewUser("sahip@uni.edu.tr");
        var member = NewUser("uye@uni.edu.tr");
        var group = new StudyGroup { Name = "Veritabanı", InviteCode = "ABCD1234", Owner = owner };
        group.Members.Add(new GroupMember { User = owner, Role = GroupRole.Owner });
        group.Members.Add(new GroupMember { User = member });
        var doc = new Document { Title = "Doc", OriginalFileName = "d.pdf", StoragePath = "p", Owner = owner };
        var deck = new FlashcardDeck { Document = doc, Owner = owner, Title = "Normalizasyon" };
        await db.Users.AddRangeAsync(owner, member);
        await db.StudyGroups.AddAsync(group);
        await db.FlashcardDecks.AddAsync(deck);
        await db.SaveChangesAsync();

        var service = CreateShareService(db);
        var request = new ShareContentRequest(SharedContentType.FlashcardDeck, deck.Id, PrivacyLevel.Group, group.Id);
        await service.CreateShareAsync(owner.Id, request);

        var notifications = await db.Notifications.ToListAsync();
        notifications.Should().ContainSingle(n => n.UserId == member.Id && n.Title == "Gruba Yeni Paylaşım");
        notifications.Should().NotContain(n => n.UserId == owner.Id);

        // Aynı gruba tekrar paylaşım yeni bildirim üretmez
        await service.CreateShareAsync(owner.Id, request);
        (await db.Notifications.CountAsync()).Should().Be(1);
    }

    // ---- Paylaşılan içeriğe erişim ----

    [Fact]
    public async Task GetQuiz_ArkadaslaraPaylasilanTest_ArkadasCozebilirYabanciGoremez()
    {
        using var db = TestHelpers.CreateDb();
        var owner = NewUser("o@uni.edu.tr");
        var friend = NewUser("f@uni.edu.tr");
        var stranger = NewUser("s@uni.edu.tr");
        var doc = new Document { Title = "Doc", OriginalFileName = "d.pdf", StoragePath = "p", Owner = owner };
        var quiz = new Quiz { Document = doc, Owner = owner, Title = "Paylaşılan Test", Status = QuizStatus.Ready };
        var question = new QuizQuestion { Quiz = quiz, QuestionText = "S1", OptionsJson = "[\"A\",\"B\",\"C\",\"D\"]", CorrectOptionIndex = 2 };
        quiz.Questions.Add(question);
        await db.Users.AddRangeAsync(owner, friend, stranger);
        await db.Quizzes.AddAsync(quiz);
        await db.Friendships.AddAsync(new Friendship { Requester = owner, Addressee = friend, Status = FriendshipStatus.Accepted });
        await db.SharedContents.AddAsync(new SharedContent
        {
            Owner = owner, Title = quiz.Title, ContentType = SharedContentType.Quiz, ContentId = quiz.Id, Privacy = PrivacyLevel.Friends
        });
        await db.SaveChangesAsync();

        var service = CreateQuizService(db);

        var detail = await service.GetQuizAsync(friend.Id, quiz.Id);
        detail.Questions.Should().HaveCount(1);

        var result = await service.SubmitAttemptAsync(friend.Id, quiz.Id,
            new SubmitQuizAttemptRequest(new List<QuizAnswerSubmissionDto> { new(question.Id, 2) }));
        result.Score.Should().Be(100);
        (await db.QuizAttempts.SingleAsync()).UserId.Should().Be(friend.Id);

        var act = () => service.GetQuizAsync(stranger.Id, quiz.Id);
        await act.Should().ThrowAsync<NotFoundException>();
    }

    [Fact]
    public async Task SharedContentAccess_PaylasilmamisIcerik_YalnizcaSahibineAcik()
    {
        using var db = TestHelpers.CreateDb();
        var owner = NewUser("own@uni.edu.tr");
        var other = NewUser("oth@uni.edu.tr");
        await db.Users.AddRangeAsync(owner, other);
        await db.SaveChangesAsync();

        var access = TestHelpers.CreateSharedAccess(db);
        var contentId = Guid.NewGuid();

        (await access.CanViewAsync(owner.Id, SharedContentType.FlashcardDeck, contentId, owner.Id)).Should().BeTrue();
        (await access.CanViewAsync(other.Id, SharedContentType.FlashcardDeck, contentId, owner.Id)).Should().BeFalse();
    }

    // ---- Çalışma grubu: davet kodu yenileme ve grup silme ----

    [Fact]
    public async Task RegenerateInviteCode_GrupSahibi_KoduDegistirirUyeYapamaz()
    {
        using var db = TestHelpers.CreateDb();
        var owner = NewUser("lead@uni.edu.tr");
        var member = NewUser("mem@uni.edu.tr");
        await db.Users.AddRangeAsync(owner, member);
        await db.SaveChangesAsync();

        var service = CreateGroupService(db);
        var group = await service.CreateGroupAsync(owner.Id, new CreateGroupRequest("İşletim Sistemleri"));
        await service.JoinGroupAsync(member.Id, new JoinGroupRequest(group.InviteCode));

        var updated = await service.RegenerateInviteCodeAsync(owner.Id, group.Id);
        updated.InviteCode.Should().HaveLength(8).And.NotBe(group.InviteCode);

        var oldCodeJoin = () => service.JoinGroupAsync(NewUser("x@uni.edu.tr").Id, new JoinGroupRequest(group.InviteCode));
        await oldCodeJoin.Should().ThrowAsync<NotFoundException>();

        var byMember = () => service.RegenerateInviteCodeAsync(member.Id, group.Id);
        await byMember.Should().ThrowAsync<ForbiddenAppException>();
    }

    [Fact]
    public async Task DeleteGroup_GrupSahibi_GrubuSilerVeGrupPaylasimlariniOzelYapar()
    {
        using var db = TestHelpers.CreateDb();
        var owner = NewUser("gs@uni.edu.tr");
        var member = NewUser("gu@uni.edu.tr");
        await db.Users.AddRangeAsync(owner, member);
        await db.SaveChangesAsync();

        var service = CreateGroupService(db);
        var group = await service.CreateGroupAsync(owner.Id, new CreateGroupRequest("Silinecek Grup"));
        await service.JoinGroupAsync(member.Id, new JoinGroupRequest(group.InviteCode));

        var share = new SharedContent
        {
            OwnerId = owner.Id, Title = "Grup Notu", ContentType = SharedContentType.Summary,
            ContentId = Guid.NewGuid(), Privacy = PrivacyLevel.Group, GroupId = group.Id
        };
        await db.SharedContents.AddAsync(share);
        await db.SaveChangesAsync();

        var byMember = () => service.DeleteGroupAsync(member.Id, group.Id);
        await byMember.Should().ThrowAsync<ForbiddenAppException>();

        await service.DeleteGroupAsync(owner.Id, group.Id);

        (await db.StudyGroups.AnyAsync(g => g.Id == group.Id)).Should().BeFalse();
        (await db.GroupMembers.AnyAsync(m => m.GroupId == group.Id)).Should().BeFalse();
        var reloaded = await db.SharedContents.SingleAsync(s => s.Id == share.Id);
        reloaded.Privacy.Should().Be(PrivacyLevel.Private);
        reloaded.GroupId.Should().BeNull();
    }

    // ---- Arkadaşlık: reddedilen istek ----

    [Fact]
    public async Task SendRequest_DahaOnceReddedilenIliski_YeniKayitAcmadanTekrarIstekOlur()
    {
        using var db = TestHelpers.CreateDb();
        var a = NewUser("fa@uni.edu.tr");
        var b = NewUser("fb@uni.edu.tr");
        await db.Users.AddRangeAsync(a, b);
        await db.SaveChangesAsync();

        var service = CreateFriendshipService(db);
        var sent = await service.SendRequestAsync(a.Id, b.Id);
        await service.RespondRequestAsync(b.Id, sent.FriendshipId, accept: false);

        // Bu kez reddeden taraf istek gönderiyor
        var again = await service.SendRequestAsync(b.Id, a.Id);

        again.Status.Should().Be(FriendshipStatus.Pending);
        var all = await db.Friendships.ToListAsync();
        all.Should().ContainSingle();
        all[0].RequesterId.Should().Be(b.Id);
        all[0].AddresseeId.Should().Be(a.Id);

        // Karşı taraf kabul edince arkadaş olurlar
        await service.RespondRequestAsync(a.Id, all[0].Id, accept: true);
        (await new FriendshipRepository(db).AreFriendsAsync(a.Id, b.Id)).Should().BeTrue();
    }

    // ---- Moderasyon kararları ----

    private static async Task<(User Admin, User Owner, User Reporter, SharedContent Share, ContentReport Report)> SeedReportAsync(AppDbContext db)
    {
        var admin = NewUser("adm@uni.edu.tr", UserRole.Admin);
        var owner = NewUser("paylasan@uni.edu.tr");
        var reporter = NewUser("sikayetci@uni.edu.tr");
        var share = new SharedContent { Owner = owner, Title = "Şüpheli Not", Privacy = PrivacyLevel.Public };
        var report = new ContentReport { Reporter = reporter, SharedContent = share, Reason = "Telif", Status = ReportStatus.Open };
        await db.Users.AddRangeAsync(admin, owner, reporter);
        await db.SharedContents.AddAsync(share);
        await db.ContentReports.AddAsync(report);
        await db.SaveChangesAsync();
        return (admin, owner, reporter, share, report);
    }

    [Fact]
    public async Task ReviewReport_IncelemeyeAl_IcerikGizlenirKararVerilmez()
    {
        using var db = TestHelpers.CreateDb();
        var (admin, _, _, share, report) = await SeedReportAsync(db);

        await CreateModerationService(db).ReviewReportAsync(admin.Id, report.Id, new ReviewReportRequest(ReportStatus.UnderReview));

        var s = await db.SharedContents.SingleAsync(x => x.Id == share.Id);
        s.IsUnderReview.Should().BeTrue();
        s.IsRemoved.Should().BeFalse();
        (await db.ContentReports.SingleAsync()).Status.Should().Be(ReportStatus.UnderReview);
        (await db.AdminActions.CountAsync()).Should().Be(0);
        (await db.Notifications.CountAsync()).Should().Be(0);
    }

    [Fact]
    public async Task ReviewReport_IcerikKaldirildi_SikayetciVeSahibeBildirimGider()
    {
        using var db = TestHelpers.CreateDb();
        var (admin, owner, reporter, share, report) = await SeedReportAsync(db);

        await CreateModerationService(db).ReviewReportAsync(admin.Id, report.Id,
            new ReviewReportRequest(ReportStatus.ContentRemoved, "Telif hakkı ihlali"));

        (await db.SharedContents.SingleAsync(x => x.Id == share.Id)).IsRemoved.Should().BeTrue();
        var notifications = await db.Notifications.ToListAsync();
        notifications.Should().Contain(n => n.UserId == reporter.Id && n.Title == "Şikâyetiniz Sonuçlandı");
        notifications.Should().Contain(n => n.UserId == owner.Id && n.Message.Contains("Telif hakkı ihlali"));
    }

    [Fact]
    public async Task ReviewReport_SikayetReddedildi_IcerikYayindaKalirYalnizcaSikayetciBilgilendirilir()
    {
        using var db = TestHelpers.CreateDb();
        var (admin, owner, reporter, share, report) = await SeedReportAsync(db);
        share.IsUnderReview = true;
        await db.SaveChangesAsync();

        await CreateModerationService(db).ReviewReportAsync(admin.Id, report.Id, new ReviewReportRequest(ReportStatus.Dismissed));

        var s = await db.SharedContents.SingleAsync(x => x.Id == share.Id);
        s.IsUnderReview.Should().BeFalse();
        s.IsRemoved.Should().BeFalse();
        var notifications = await db.Notifications.ToListAsync();
        notifications.Should().ContainSingle(n => n.UserId == reporter.Id);
        notifications.Should().NotContain(n => n.UserId == owner.Id);
    }

    [Fact]
    public async Task ReviewReport_GecersizKarar_BusinessValidationExceptionFirlatir()
    {
        using var db = TestHelpers.CreateDb();
        var (admin, _, _, _, report) = await SeedReportAsync(db);

        var act = () => CreateModerationService(db).ReviewReportAsync(admin.Id, report.Id, new ReviewReportRequest(ReportStatus.Open));

        await act.Should().ThrowAsync<BusinessValidationException>();
    }
}
