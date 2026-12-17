using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using SesliAsistan.Business.Exceptions;
using SesliAsistan.Business.Speech;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta8.Kartlar;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;

namespace SesliAsistan.YapayZeka.Hafta9.Tests;

/// <summary>FlashcardGenerationService (KaynakliKartUretimServisi) için 5 senaryo.</summary>
public class KartUretimTests
{
    private const string BolumMetni =
        "Bağlı liste, her düğümün bir sonraki düğümün adresini tuttuğu yapıdır. " +
        "Bağlı listede eleman ekleme ve silme işlemleri kolaydır. " +
        "Buna karşın bir elemana ulaşmak için listeyi baştan gezmek gerekir. " +
        "Yığın, son giren elemanın ilk çıktığı bir yapıdır.";

    private static readonly Guid Belge = Guid.NewGuid();
    private static readonly Guid Bolum = Guid.NewGuid();

    private sealed class SahteModel(string cevap) : IKartModeli
    {
        public string Ad => "Sahte";
        public int Cagri { get; private set; }
        public string? SonSistem { get; private set; }
        public string? SonKullanici { get; private set; }
        public Task<string?> TamamlaAsync(string s, string k, CancellationToken ct = default)
        {
            Cagri++; SonSistem = s; SonKullanici = k;
            return Task.FromResult<string?>(cevap);
        }
    }

    private sealed class BellekBolumler : IBolumOkuyucu
    {
        public Task<BolumIcerigi?> OkuAsync(Guid belgeId, Guid bolumId, CancellationToken ct = default) =>
            Task.FromResult(belgeId == Belge && bolumId == Bolum
                ? new BolumIcerigi(Bolum, "Bağlı Listeler", BolumMetni)
                : null);
    }

    private static KaynakliKartUretimServisi Servis(SahteModel model) => new(
        new BellekBolumler(), model, new KartDogrulayici(),
        new GuvenliKartUretici(new TerimFiltresi(new KeyTermExtractor()), new GenisTanimEslestirici(new DefinitionMatcher()),
            new GenisKartGuvenDegerlendirici()),
        NullLogger<KaynakliKartUretimServisi>.Instance);

    private static string Json(params (string front, string back, string? quote)[] kartlar) =>
        System.Text.Json.JsonSerializer.Serialize(new { cards = kartlar.Select(k => new { k.front, k.back, quote = k.quote }) });

    private const string GecerliAlinti = "Bağlı liste, her düğümün bir sonraki düğümün adresini tuttuğu yapıdır.";

    [Fact]
    public async Task Istem_KaynakKisitlamaKosulunuVeKurallariIcerir()
    {
        var model = new SahteModel(Json(("Bağlı liste nedir?", "Her düğümün sonraki düğümün adresini tuttuğu yapıdır.", GecerliAlinti)));
        await Servis(model).UretAsync(Belge, Bolum, 5);

        model.SonSistem.Should().Contain("Yalnızca verilen bölüm metninden üret, dış bilgi ekleme.")
            .And.Contain("en fazla 12 kelime")
            .And.Contain("HARFİ HARFİNE")
            .And.Contain("Alıntı zorunludur");
        model.SonKullanici.Should().Contain(BolumMetni).And.Contain("en fazla 5 bilgi kartı");
    }

    [Fact]
    public async Task DisBilgiUretenKartReddedilir_HicGecerliKartYoksaKuralTabanliyaDonulur()
    {
        var model = new SahteModel(Json(
            // Metinde olmayan tarih ve isim
            ("Bağlı liste ne zaman bulundu?", "Bağlı liste 1955 yılında Allen Newell tarafından geliştirildi.", GecerliAlinti),
            // Metinde olmayan kavramlar
            ("Yığın nedir?", "Yığın, özyinelemeli fonksiyon çağrılarında çerçeve saklayan donanım yazmacıdır.",
                "Yığın, son giren elemanın ilk çıktığı bir yapıdır.")));

        var sonuc = await Servis(model).UretAsync(Belge, Bolum);

        sonuc.Elenenler.Should().HaveCount(2).And.OnlyContain(e => e.Neden == KartRetNedeni.DisBilgi);
        sonuc.Kaynak.Should().Be(KartUretimKaynagi.KuralTabanli);
        sonuc.Kartlar.Should().NotBeEmpty();
        sonuc.Kartlar.Should().NotContain(k => k.Back.Contains("1955") || k.Back.Contains("Newell"));
    }

    [Fact]
    public async Task ArkaYuzMetindenUzaklasirsaAlintiYazilir_AyniArkaYuzTekrarlanmaz()
    {
        const string alinti = "Bağlı listede eleman ekleme ve silme işlemleri kolaydır.";
        var model = new SahteModel(Json(
            ("Ekleme", "Eleman ekleme ve silme işlemlerinin pratik, zahmetsiz gerçekleştirilmesi.", alinti),
            ("Silme", "Eleman ekleme ve silme işlemlerinin pratik, zahmetsiz gerçekleştirilmesi.", alinti)));

        var sonuc = await Servis(model).UretAsync(Belge, Bolum);

        sonuc.Kaynak.Should().Be(KartUretimKaynagi.GenAI);
        var kart = sonuc.Kartlar.Should().ContainSingle().Subject;
        kart.Back.Should().Be(alinti);
        kart.NeedsReview.Should().BeTrue();
    }

    [Fact]
    public void AciklamaKelimeleriVeBuyukIHarfi_DisBilgiSayilmaz()
    {
        const string slayt = "İşlem Gücü Maliyeti\nVeri Saklama Maliyeti\nSon 10 yılda 50x azaldı";
        new KartDogrulayici().Dogrula(
            new HamKart("İşlem gücü maliyeti", "Son 10 yılda 50x azaldığı ifade edilen işlem gücü maliyetidir.", "Son 10 yılda 50x azaldı"), slayt)
            .Should().Be(KartDogrulamaSonucu.Tamam);
    }

    [Fact]
    public void BozukJson_SaglamKartlarKurtarilir()
    {
        var kartlar = KartIstemi.Cozumle("{\"cards\":[{\"front\":\"A\",\"back\":\"B\",\"quote\":\"C\"},{\"front\":\"D\",\"back\":\"yarım");
        kartlar.Should().ContainSingle().Which.Front.Should().Be("A");
    }

    [Fact]
    public async Task OnYuzOnIkiKelimeSiniriniAsanKartReddedilir()
    {
        var onIki = "Bağlı listede bir elemana ulaşmak için listenin tam neresinden başlayarak gezmek gerekir?";
        var onUc = "Bağlı listede herhangi bir elemana ulaşmak için listenin tam neresinden başlayarak gezmek gerekir?";
        KartDogrulayici.KelimeSay(onIki).Should().Be(12);
        KartDogrulayici.KelimeSay(onUc).Should().Be(13);

        var model = new SahteModel(Json(
            (onIki, "Listeyi baştan gezmek gerekir.", "Buna karşın bir elemana ulaşmak için listeyi baştan gezmek gerekir."),
            (onUc, "Listeyi baştan gezmek gerekir.", "Buna karşın bir elemana ulaşmak için listeyi baştan gezmek gerekir.")));

        var sonuc = await Servis(model).UretAsync(Belge, Bolum);

        sonuc.Kaynak.Should().Be(KartUretimKaynagi.GenAI);
        sonuc.Kartlar.Should().ContainSingle().Which.Front.Should().Be(onIki);
        sonuc.Elenenler.Should().ContainSingle().Which.Neden.Should().Be(KartRetNedeni.OnYuzCokUzun);
    }

    [Fact]
    public async Task ArkaYuzdeKaynakAlintisiZorunlu()
    {
        var model = new SahteModel(Json(
            ("Bağlı liste nedir?", "Her düğümün sonraki düğümün adresini tuttuğu yapıdır.", null),
            ("Bağlı listede ekleme nasıldır?", "Ekleme ve silme işlemleri kolaydır.", "Bağlı listede ekleme her zaman O(1) sürer."),
            // Alıntı metinle aynı ama büyük/küçük harf ve tırnak farkı var: kabul edilir
            ("Bağlı liste nedir?", "Her düğümün sonraki düğümün adresini tuttuğu yapıdır.",
                "“bağlı liste, her düğümün bir sonraki düğümün adresini tuttuğu yapıdır”")));

        var sonuc = await Servis(model).UretAsync(Belge, Bolum);

        sonuc.Elenenler.Select(e => e.Neden).Should().Equal(KartRetNedeni.AlintiYok, KartRetNedeni.AlintiMetindeYok);
        var kart = sonuc.Kartlar.Should().ContainSingle().Subject;
        kart.Alinti.Should().NotBeNullOrWhiteSpace();
        kart.Back.Should().StartWith("Her düğümün sonraki düğümün adresini tuttuğu yapıdır.")
            .And.EndWith($"Kaynak: “{kart.Alinti}”");
    }

    [Fact]
    public async Task GecersizBolumIdIleIstekReddedilir()
    {
        var model = new SahteModel(Json(("Bağlı liste nedir?", "Düğümlerden oluşan yapıdır.", GecerliAlinti)));
        var servis = Servis(model);

        await servis.Invoking(s => s.UretAsync(Belge, Guid.Empty)).Should().ThrowAsync<BusinessValidationException>();
        await servis.Invoking(s => s.UretAsync(Belge, Guid.NewGuid())).Should().ThrowAsync<NotFoundException>();
        await servis.Invoking(s => s.UretAsync(Guid.NewGuid(), Bolum)).Should().ThrowAsync<NotFoundException>();
        model.Cagri.Should().Be(0, "geçersiz istekte GenAI'ye hiç gidilmemeli");
    }
}
