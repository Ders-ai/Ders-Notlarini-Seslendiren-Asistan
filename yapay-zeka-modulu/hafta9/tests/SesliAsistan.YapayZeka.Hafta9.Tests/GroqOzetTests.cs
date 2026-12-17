using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Options;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta7.Kota;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;
using SesliAsistan.YapayZeka.Hafta9.Ozet;
using SesliAsistan.YapayZeka.Yedekler;

namespace SesliAsistan.YapayZeka.Hafta9.Tests;

/// <summary>Groq sesli özeti: istem, kod tarafındaki uydurma kontrolü ve TextRank'e dönüş. Gerçek Groq'a istek atılmaz.</summary>
public class GroqOzetTests
{
    private const string BolumMetni =
        "Normalizasyon, ilişkisel veritabanı tasarımında veri tekrarını azaltma sürecidir.\n" +
        "Birinci normal form her hücrenin tek değer içermesini ister.\n" +
        "İkinci normal form kısmi bağımlılıkları ortadan kaldırır.\n" +
        "Codd bu kuralları 1970 yılında IBM'de önerdi.\n" +
        "Normalizasyon her zaman performansı artırmaz.\n" +
        "Bu kurallar güncelleme anomalilerinin yaklaşık %40'ını önler.";

    // ---- Sahte model ve yardımcılar ----

    private sealed class SahteModel : IKartModeli
    {
        private readonly Queue<Func<string?>> _cevaplar;
        public SahteModel(params string?[] cevaplar) =>
            _cevaplar = new Queue<Func<string?>>(cevaplar.Select(c => (Func<string?>)(() => c)));
        public SahteModel(Func<string?> cevap) => _cevaplar = new Queue<Func<string?>>([cevap]);
        public string Ad => "Sahte";
        public int Cagri { get; private set; }
        public List<string> Kullanicilar { get; } = [];
        public string? SonSistem { get; private set; }
        public Task<string?> TamamlaAsync(string s, string k, CancellationToken ct = default)
        {
            Cagri++; SonSistem = s; Kullanicilar.Add(k);
            var f = _cevaplar.Count > 1 ? _cevaplar.Dequeue() : _cevaplar.Peek();
            return Task.FromResult(f());
        }
    }

    private sealed class SahteHttp(Func<HttpRequestMessage, HttpResponseMessage> yanit) : HttpMessageHandler
    {
        public int Cagri { get; private set; }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken ct)
        {
            Cagri++;
            return Task.FromResult(yanit(istek));
        }
    }

    private static GroqOzetServisi Servis(IKartModeli model, GroqOzetAyarlari? ayarlar = null,
        IDakikalikTokenButcesi? butce = null, OzetParcaOnbellegi? parcalar = null) =>
        new(model, new OzetDogrulayici(), butce ?? new DakikalikTokenButcesi(1_000_000), parcalar ?? new OzetParcaOnbellegi(),
            Options.Create(ayarlar ?? new GroqOzetAyarlari()), NullLogger<GroqOzetServisi>.Instance);

    private static string Json(params (string text, string? quote)[] cumleler) =>
        JsonSerializer.Serialize(new { sentences = cumleler.Select(c => new { c.text, c.quote }) });

    private static readonly (string, string?) Gecerli1 = (
        "Normalizasyon veritabanı tasarımında veri tekrarını azaltır.",
        "Normalizasyon, ilişkisel veritabanı tasarımında veri tekrarını azaltma sürecidir.");
    private static readonly (string, string?) Gecerli2 = (
        "İkinci normal form kısmi bağımlılıkları kaldırır.",
        "İkinci normal form kısmi bağımlılıkları ortadan kaldırır.");
    private static readonly (string, string?) Gecerli3 = (
        "Codd bu kuralları 1970 yılında IBM'de önerdi.",
        "Codd bu kuralları 1970 yılında IBM'de önerdi.");

    private static OzetDogrulamaSonucu Dogrula(string cumle, string? alinti) =>
        new OzetDogrulayici().Dogrula(new HamOzetCumlesi(cumle, alinti), new OzetKaynagi(BolumMetni));

    // ---- 1. Geçerli özet ----

    [Fact]
    public async Task GecerliOzet_GroqOzetiDoner_IstemKurallariIcerir()
    {
        var model = new SahteModel(Json(Gecerli1, Gecerli2, Gecerli3));

        var sonuc = await Servis(model).OzetleAsync(BolumMetni, "Normalizasyon", SummaryLength.Medium);

        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Groq);
        sonuc.Elenenler.Should().BeEmpty();
        sonuc.Cumleler.Should().HaveCount(3);
        sonuc.Metin.Should().Be(string.Join(" ", Gecerli1.Item1, Gecerli2.Item1, Gecerli3.Item1));
        model.SonSistem.Should().Contain("Yalnızca verilen bölüm metnini kullan")
            .And.Contain("Madde işareti").And.Contain("parantez")
            .And.Contain("HARFİ HARFİNE")
            .And.Contain("\"sentences\"");
        model.Kullanicilar.Single().Should().Contain(BolumMetni).And.Contain("5-7 cümle");
    }

    [Fact]
    public void Uzunluklar_BirbirindenBelirginFarkli()
    {
        var kisa = OzetIstemi.CumleAraligi(SummaryLength.Short);
        var orta = OzetIstemi.CumleAraligi(SummaryLength.Medium);
        var detayli = OzetIstemi.CumleAraligi(SummaryLength.Detailed);
        kisa.EnFazla.Should().BeLessThan(orta.EnAz);
        orta.EnFazla.Should().BeLessThan(detayli.EnAz);
        OzetIstemi.KullaniciIstemi(null, "x", SummaryLength.Short).Should().Contain("2-3 cümle").And.Contain("ana fikr");
        OzetIstemi.KullaniciIstemi(null, "x", SummaryLength.Detailed).Should().Contain("10-14 cümle").And.Contain("ayrıntı");
    }

    [Fact]
    public void ModelMaddeVeParantezYazarsaTemizlenir()
    {
        GroqOzetServisi.Temizle("- Birinci normal form (1NF) tek değer ister")
            .Should().Be("Birinci normal form, 1NF, tek değer ister.");
    }

    // ---- 2. Uydurma sayı ----

    [Fact]
    public void UydurmaSayi_AlintidaGecmeyenSayiliCumleElenir()
    {
        // Metinde ve alıntıda 1970 var, cümlede 1972
        Dogrula("Codd bu kuralları 1972 yılında IBM'de önerdi.", "Codd bu kuralları 1970 yılında IBM'de önerdi.")
            .Neden.Should().Be(OzetRetNedeni.SayiAlintidaYok);
        // Sayı metinde var ama cümlenin kendi alıntısında yok
        Dogrula("Normalizasyon anomalilerin %40'ını önler.", "Normalizasyon, ilişkisel veritabanı tasarımında veri tekrarını azaltma sürecidir.")
            .Neden.Should().Be(OzetRetNedeni.SayiAlintidaYok);
        // Yazıyla yazılmış uydurma sayı
        Dogrula("Normalizasyon üç normal formdan oluşur.", "Birinci normal form her hücrenin tek değer içermesini ister.")
            .Neden.Should().Be(OzetRetNedeni.SayiAlintidaYok);
        // Yüzde kendi alıntısında geçiyorsa kabul
        Dogrula("Bu kurallar anomalilerin yaklaşık %40'ını önler.", "Bu kurallar güncelleme anomalilerinin yaklaşık %40'ını önler.")
            .Gecerli.Should().BeTrue();
    }

    // ---- 3. Uydurma isim ----

    [Fact]
    public void UydurmaIsimVeKisaltma_MetindeGecmiyorsaElenir()
    {
        Dogrula("Codd ve Boyce bu kuralları 1970 yılında önerdi.", "Codd bu kuralları 1970 yılında IBM'de önerdi.")
            .Neden.Should().Be(OzetRetNedeni.OzelIsimMetindeYok);
        Dogrula("Normalizasyon SQL veritabanı tasarımında veri tekrarını azaltır.",
                "Normalizasyon, ilişkisel veritabanı tasarımında veri tekrarını azaltma sürecidir.")
            .Neden.Should().Be(OzetRetNedeni.OzelIsimMetindeYok);
        // Metinde ekli hâliyle geçen isim ("IBM'de") kabul edilir
        Dogrula("Kuralları 1970 yılında IBM'deki Codd önerdi.", "Codd bu kuralları 1970 yılında IBM'de önerdi.")
            .Gecerli.Should().BeTrue();
    }

    // ---- 4. Metinde olmayan alıntı ----

    [Fact]
    public void MetindeOlmayanAlinti_Elenir_BoslukVeHarfFarkiSayilmaz()
    {
        Dogrula("Normalizasyon veri tekrarını azaltır.", "Normalizasyon sorgu hızını her durumda iki katına çıkarır.")
            .Neden.Should().Be(OzetRetNedeni.AlintiMetindeYok);
        Dogrula("Normalizasyon veri tekrarını azaltır.", null)
            .Neden.Should().Be(OzetRetNedeni.AlintiYok);
        // Satır sonu, fazla boşluk ve büyük/küçük harf farkı: birebir sayılır
        Dogrula("Normalizasyon veri tekrarını azaltır.",
                "NORMALİZASYON, ilişkisel   veritabanı\ntasarımında veri tekrarını azaltma sürecidir")
            .Gecerli.Should().BeTrue();
        // Birebir değil ama metindeki bir cümleye güçlü bağlı (ekler değişmiş): kabul
        Dogrula("Birinci normal form tek değer ister.", "Birinci normal form her hücrenin tek değeri içermesini istiyor.")
            .Gecerli.Should().BeTrue();
        // Kelimeleri metinde geçen ama uydurma sayı içeren alıntı
        Dogrula("İkinci normal form kısmi bağımlılıkları kaldırır.", "İkinci normal form 3 kısmi bağımlılığı ortadan kaldırır.")
            .Neden.Should().Be(OzetRetNedeni.AlintiMetindeYok);
    }

    // ---- 5. Olumsuzluk farkı ----

    [Fact]
    public void OlumsuzlukFarki_IkiYondeElenir()
    {
        const string alinti = "Normalizasyon her zaman performansı artırmaz.";
        Dogrula("Normalizasyon her zaman performansı artırır.", alinti)
            .Neden.Should().Be(OzetRetNedeni.OlumsuzlukFarki);
        Dogrula("Normalizasyon performansı her zaman artırır değil gibi görünür.", alinti)
            .Gecerli.Should().BeTrue("iki tarafta da olumsuzluk var");
        Dogrula("İkinci normal form kısmi bağımlılıkları kaldırmaz.", "İkinci normal form kısmi bağımlılıkları ortadan kaldırır.")
            .Neden.Should().Be(OzetRetNedeni.OlumsuzlukFarki);
        Dogrula("Normalizasyon her zaman performansı artırmaz.", alinti).Gecerli.Should().BeTrue();
    }

    [Fact]
    public void MetinDisiKelimelerleKurulanCumleElenir()
    {
        Dogrula("Normalizasyon bulut sunucularında yapay zekâ modellerini hızlandırır.",
                "Normalizasyon, ilişkisel veritabanı tasarımında veri tekrarını azaltma sürecidir.")
            .Neden.Should().Be(OzetRetNedeni.DisBilgi);
    }

    // ---- 6. Çoğu cümlesi elenen özet ----

    [Fact]
    public async Task CumlelerinYarisindanFazlasiElenirse_GroqOzetiKullanilmaz()
    {
        var model = new SahteModel(Json(
            Gecerli1,
            ("Codd bu kuralları 1975 yılında Oracle'da önerdi.", Gecerli3.Item2),
            ("Normalizasyon her zaman performansı artırır.", "Normalizasyon her zaman performansı artırmaz.")));

        var sonuc = await Servis(model).OzetleAsync(BolumMetni, null, SummaryLength.Short);

        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Yedek);
        sonuc.Metin.Should().BeNull();
        sonuc.Elenenler.Should().HaveCount(2);
        sonuc.YedekNedeni.Should().Contain("yarısından fazlası");
    }

    [Fact]
    public async Task YarisiElenirse_KalanCumlelerleGroqOzetiKullanilir_ElenenOzettenCikarilir()
    {
        var model = new SahteModel(Json(Gecerli1, ("Codd bu kuralları 1975 yılında önerdi.", Gecerli3.Item2)));

        var sonuc = await Servis(model).OzetleAsync(BolumMetni, null, SummaryLength.Short);

        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Groq);
        sonuc.Metin.Should().Be(Gecerli1.Item1).And.NotContain("1975");
        sonuc.Elenenler.Should().ContainSingle().Which.Neden.Should().Be(OzetRetNedeni.SayiAlintidaYok);
    }

    // ---- 7. Anahtarsız çalışma (gerçek GroqKartModeli, sahte HTTP) ----

    [Fact]
    public async Task AnahtarYoksa_HttpIstegiAtilmaz_YedekDoner()
    {
        var http = new SahteHttp(_ => throw new InvalidOperationException("İstek atılmamalıydı"));
        var model = new GroqKartModeli(new HttpClient(http), Options.Create(new GroqOptions { ApiKey = "" }));

        var sonuc = await Servis(model).OzetleAsync(BolumMetni, null, SummaryLength.Medium);

        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Yedek);
        sonuc.YedekNedeni.Should().Contain("API anahtarı");
        http.Cagri.Should().Be(0);
    }

    // ---- 8. 429 ----

    [Fact]
    public async Task Groq429Donerse_YedekDoner_KotaDoluIsaretlenir()
    {
        var http = new SahteHttp(_ => new HttpResponseMessage(HttpStatusCode.TooManyRequests));
        var kota = new KotaSayaci(new KotaOptions(), NullLogger<KotaSayaci>.Instance, TimeProvider.System);
        var model = new GroqKartModeli(new HttpClient(http), Options.Create(new GroqOptions { ApiKey = "test-anahtari" }), kota);
        var servis = Servis(model);

        var sonuc = await servis.OzetleAsync(BolumMetni, null, SummaryLength.Medium);

        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Yedek);
        sonuc.YedekNedeni.Should().Contain("429");
        kota.YeterliMi(KotaSayaci.Groq, 1).Should().BeFalse();

        // Kota dolu: sonraki istekte Groq'a hiç gidilmez
        (await servis.OzetleAsync(BolumMetni, null, SummaryLength.Short)).Kaynak.Should().Be(OzetKaynagiTuru.Yedek);
        http.Cagri.Should().Be(1);
    }

    [Fact]
    public async Task GroqIstegi_JsonObjectKullanmaz()
    {
        string? govde = null;
        var http = new SahteHttp(istek =>
        {
            govde = istek.Content!.ReadAsStringAsync().Result;
            var cevap = JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = Json(Gecerli1, Gecerli2) } } } });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(cevap) };
        });
        var model = new GroqKartModeli(new HttpClient(http), Options.Create(new GroqOptions { ApiKey = "test-anahtari" }));

        var sonuc = await Servis(model).OzetleAsync(BolumMetni, null, SummaryLength.Short);

        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Groq);
        govde.Should().NotContain("response_format").And.NotContain("json_object");
    }

    // ---- 9. Bozuk JSON ve zaman aşımı ----

    [Theory]
    [InlineData("Üzgünüm, bu metni özetleyemiyorum.")]
    [InlineData("{\"sentences\": \"yok\"}")]
    [InlineData("{\"sentences\":[{\"text\":\"yarım")]
    [InlineData("")]
    public async Task BozukJson_YedekDoner(string cevap)
    {
        var sonuc = await Servis(new SahteModel(cevap)).OzetleAsync(BolumMetni, null, SummaryLength.Medium);
        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Yedek);
        sonuc.YedekNedeni.Should().Contain("çözümlenemedi");
    }

    [Fact]
    public void YarimKalanJson_SaglamCumlelerKurtarilir()
    {
        OzetIstemi.Cozumle("{\"sentences\":[{\"text\":\"A\",\"quote\":\"B\"},{\"text\":\"C\",\"quote\":\"yarım")
            .Should().ContainSingle().Which.Text.Should().Be("A");
    }

    [Fact]
    public async Task ZamanAsimi_YedekDoner()
    {
        var yavas = new YavasModel();
        var sonuc = await Servis(yavas, new GroqOzetAyarlari { ToplamSureSaniye = 1 })
            .OzetleAsync(BolumMetni, null, SummaryLength.Medium);
        sonuc.Kaynak.Should().Be(OzetKaynagiTuru.Yedek);
        sonuc.YedekNedeni.Should().Contain("zaman aşımı");
    }

    private sealed class YavasModel : IKartModeli
    {
        public string Ad => "Yavaş";
        public async Task<string?> TamamlaAsync(string s, string k, CancellationToken ct = default)
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return null;
        }
    }

    // ---- Uzun bölüm ve dakikalık token sınırı ----

    [Fact]
    public async Task UzunBolum_ParcaParcaOzetlenir_TokenSiniriAsilmaz_SonrakiIstekKaldigiYerdenDevamEder()
    {
        // ~10.000 karakterlik iki parça: her parça tek başına sınıra sığar, ikisi aynı dakikaya sığmaz
        var paragraf = string.Join("\n", Enumerable.Repeat(BolumMetni, 25));
        var uzun = paragraf + "\n\n" + paragraf;
        uzun.Length.Should().BeGreaterThan(10_000);
        var parcalar = GroqOzetServisi.Parcala(uzun, 10_000);
        parcalar.Should().HaveCount(2).And.OnlyContain(p => p.Length <= 10_000);

        var model = new SahteModel(Json(Gecerli1, Gecerli2), Json(Gecerli3, Gecerli2));
        var butce = new DakikalikTokenButcesi(8_000);
        var onbellek = new OzetParcaOnbellegi();
        var servis = Servis(model, butce: butce, parcalar: onbellek);

        var ilk = await servis.OzetleAsync(uzun, null, SummaryLength.Medium);
        ilk.Kaynak.Should().Be(OzetKaynagiTuru.Yedek, "ikinci parça bu dakikada 8.000 tokenı aşacaktı");
        ilk.YedekNedeni.Should().Contain("1/2 parça hazır");
        model.Cagri.Should().Be(1);

        // Bütçe açıldığında (yeni dakika) yalnızca kalan parça istenir
        var servis2 = Servis(model, butce: new DakikalikTokenButcesi(8_000), parcalar: onbellek);
        var ikinci = await servis2.OzetleAsync(uzun, null, SummaryLength.Medium);
        ikinci.Kaynak.Should().Be(OzetKaynagiTuru.Groq);
        model.Cagri.Should().Be(2);
        model.Kullanicilar.Should().OnlyContain(k => k.Contains("parçasıdır"));
        // Aynı cümle iki parçadan gelirse bir kez okunur
        ikinci.Cumleler.Select(c => c.Metin).Should().Equal(Gecerli1.Item1, Gecerli2.Item1, Gecerli3.Item1);
    }

    [Fact]
    public async Task TokenButcesi_PencereDolunca_BeklemeSiniriniAsarsaReddeder()
    {
        var butce = new DakikalikTokenButcesi(8_000);
        (await butce.AyirAsync(6_000, TimeSpan.Zero)).Should().BeTrue();
        (await butce.AyirAsync(2_000, TimeSpan.Zero)).Should().BeTrue();
        (await butce.AyirAsync(1, TimeSpan.FromSeconds(5))).Should().BeFalse();
        (await butce.AyirAsync(9_000, TimeSpan.FromMinutes(5))).Should().BeFalse("tek istek sınırı aşıyor");
    }

    // ---- Ortak kök karşılaştırması ----

    [Fact]
    public void KartDogrulayiciIleAyniKokKarsilastirmasiKullanilir()
    {
        var kokler = Kaynak.KaynakKokKarsilastirici.Kokler(BolumMetni);
        Kaynak.KaynakKokKarsilastirici.KaynakOrani("İkinci normal form kısmi bağımlılıkları kaldırır.", kokler)
            .Should().Be(1.0);
        Kaynak.KaynakKokKarsilastirici.KaynakOrani("Bulut sunucuları yapay zekâ modellerini hızlandırır.", kokler)
            .Should().Be(0.0);
    }
}
