using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;
using SesliAsistan.Degerlendirme;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Olcum;
using SesliAsistan.YapayZeka.Yedekler;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta7.Olcum;
using SesliAsistan.YapayZeka.Hafta8.Kartlar;
using SesliAsistan.YapayZeka.Hafta8.Ozet;

Console.OutputEncoding = Encoding.UTF8;
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;

if (args.Length == 0 || args[0] is "-h" or "--help" or "yardim")
{
    Yardim();
    return 0;
}

var secenekler = Secenekler(args.Skip(1).ToArray());
try
{
    return args[0] switch
    {
        "rouge" => await RougeAsync(secenekler),
        "kart-tablo" => await KartTabloAsync(secenekler),
        "test-tablo" => await TestTabloAsync(secenekler),
        "puanla" => Puanla(secenekler),
        "icerik-kaybi" => await IcerikKaybiAsync(secenekler),
        "kalip-adaylari" => await KalipAdaylariAsync(secenekler),
        _ => Hata($"Bilinmeyen komut: {args[0]}")
    };
}
catch (Exception ex) when (ex is ArgumentException or FileNotFoundException or JsonException)
{
    return Hata(ex.Message);
}

static int Hata(string mesaj)
{
    Console.Error.WriteLine("HATA: " + mesaj);
    Console.Error.WriteLine("Yardım için: degerlendirme yardim");
    return 1;
}

static void Yardim() => Console.WriteLine("""
Ders Asistanı - Yapay zekâ doğruluk ölçüm aracı (Hafta 6)

Komutlar:
  rouge       --veri referanslar.json [--cikti rouge.csv] [--kok evet|hayir] [--surum 8]
              TextRank özetlerini (kısa/orta/detaylı) ekibin yazdığı referans özetlerle karşılaştırır.
  kart-tablo  --bolumler bolumler.json|belge.pdf|belge.docx [--cikti kartlar.csv] [--surum 8]
              Bilgi kartlarını üretir; 'dogru' sütunu insan tarafından E/H ile doldurulur.
  test-tablo  --bolumler ... [--cikti testler.csv] [--adet 5] [--saglayici zincir|groq|ollama|mock]
              Test sorularını üretir; 'dogru_mu' ve 'metne_dayali_mi' sütunları insan tarafından doldurulur.
              Groq anahtarı: GROQ_API_KEY ortam değişkeni. Ollama: OLLAMA_URL, OLLAMA_MODEL.
  puanla      [--kartlar kartlar.csv] [--testler testler.csv] [--rouge rouge.csv] [--cikti ozet.md]
              Etiketlenmiş tablolardan doğruluk oranlarını hesaplar ve rapora girecek özeti yazar.

  --surum 8   Hafta 8 iyileştirmeleriyle çalıştırır (konum/başlık ağırlıklı özet, terim filtresi,
              yeni tanım kalıpları). Verilmezse uygulamanın mevcut kodu ölçülür; ikisini karşılaştırın.

Hafta 7:
  icerik-kaybi  --belge belge.pdf|belge.docx --referans gercek.txt|gercek.docx [--cikti kayip.csv]
              Uygulamanın çıkardığı metni belgenin gerçek metniyle karşılaştırır (gereksinim: kayıp < %5).
              Birden fazla belge için --belge ve --referans virgülle ayrılmış listeler alır.
  kalip-adaylari --duzeltmeler kart-duzeltmeleri.jsonl [--en-az 2]
              Kullanıcı kart düzeltmelerinden yeni tanım kalıbı adaylarını listeler.
""");

static Dictionary<string, string> Secenekler(string[] a)
{
    var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    for (int i = 0; i < a.Length; i++)
    {
        if (!a[i].StartsWith("--")) continue;
        var anahtar = a[i][2..];
        d[anahtar] = i + 1 < a.Length && !a[i + 1].StartsWith("--") ? a[++i] : "evet";
    }
    return d;
}

static string Gerekli(Dictionary<string, string> s, string ad)
    => s.TryGetValue(ad, out var v) ? v : throw new ArgumentException($"--{ad} parametresi gerekli.");

static string Yuzde(double? d) => d is null ? "-" : (d.Value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
static string F(double d) => d.ToString("0.000", CultureInfo.InvariantCulture);

// ---------------------------------------------------------------- rouge
static async Task<int> RougeAsync(Dictionary<string, string> s)
{
    var veriYolu = Gerekli(s, "veri");
    var cikti = s.GetValueOrDefault("cikti", "rouge.csv");
    var kok = !string.Equals(s.GetValueOrDefault("kok", "evet"), "hayir", StringComparison.OrdinalIgnoreCase);

    var kayitlar = JsonSerializer.Deserialize<List<RougeKaydi>>(await File.ReadAllTextAsync(veriYolu),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
    var surum8 = s.GetValueOrDefault("surum") == "8";
    var eski = new TextRankSummarizer();
    var yeni = new KonumAgirlikliOzetleyici();
    var satirlar = new List<IReadOnlyList<string?>>();
    var ortalama = new Dictionary<string, List<(double r1, double rl)>>();

    foreach (var k in kayitlar)
    {
        foreach (var (ad, uzunluk, referans) in new[]
                 {
                     ("kisa", SummaryLength.Short, k.Referanslar?.Kisa),
                     ("orta", SummaryLength.Medium, k.Referanslar?.Orta),
                     ("detayli", SummaryLength.Detailed, k.Referanslar?.Detayli)
                 })
        {
            if (string.IsNullOrWhiteSpace(referans)) continue;
            var ozet = surum8 ? yeni.Ozetle(k.Metin ?? "", k.Baslik, uzunluk) : eski.Summarize(k.Metin ?? "", uzunluk);
            var r1 = Rouge.Rouge1(ozet, referans, kok);
            var rl = Rouge.RougeL(ozet, referans, kok);
            satirlar.Add(new[] { k.Id, ad, F(r1.Kesinlik), F(r1.Duyarlilik), F(r1.F1), F(rl.F1),
                Rouge.Parcala(ozet, false).Count.ToString(), Rouge.Parcala(referans, false).Count.ToString(), ozet });
            if (!ortalama.TryGetValue(ad, out var l)) ortalama[ad] = l = new();
            l.Add((r1.F1, rl.F1));
        }
    }

    Csv.Yaz(cikti, new[] { "id", "uzunluk", "rouge1_kesinlik", "rouge1_duyarlilik", "rouge1_f1", "rougeL_f1",
        "ozet_kelime", "referans_kelime", "uretilen_ozet" }, satirlar);

    Console.WriteLine($"ROUGE sonuçları ({(surum8 ? "Hafta 8 özetleyici" : "mevcut özetleyici")}, {(kok ? "F5 kök ile" : "kelimenin kendisiyle")}), {kayitlar.Count} belge:");
    foreach (var (ad, l) in ortalama)
        Console.WriteLine($"  {ad,-8} n={l.Count,-3} ROUGE-1 F1={F(l.Average(x => x.r1))}  ROUGE-L F1={F(l.Average(x => x.rl))}");
    Console.WriteLine($"Ayrıntılar: {Path.GetFullPath(cikti)}");
    return 0;
}

// ---------------------------------------------------------------- kart-tablo
static async Task<int> KartTabloAsync(Dictionary<string, string> s)
{
    var bolumler = await Bolumler.OkuAsync(Gerekli(s, "bolumler"));
    var cikti = s.GetValueOrDefault("cikti", "kartlar.csv");
    var surum8 = s.GetValueOrDefault("surum") == "8";
    IKeyTermExtractor cikarici = surum8 ? new TerimFiltresi(new KeyTermExtractor()) : new KeyTermExtractor();
    IDefinitionMatcher eslestirici = surum8 ? new GenisTanimEslestirici(new DefinitionMatcher()) : new DefinitionMatcher();
    IKartGuvenDegerlendirici guvenDegerlendirici = surum8 ? new GenisKartGuvenDegerlendirici() : new KartGuvenDegerlendirici();
    var satirlar = new List<IReadOnlyList<string?>>();
    int kalip = 0;

    foreach (var b in bolumler)
    {
        int no = 0;
        foreach (var t in cikarici.ExtractKeyTerms(b.Metin, b.Baslik))
        {
            var tanim = eslestirici.FindDefinition(t.Term, b.Metin);
            var guven = guvenDegerlendirici.Degerlendir(t.Term, tanim, b.Metin);
            if (guven.Kaynak == TanimKaynagi.Kalip) kalip++;
            // Tanım bulunamazsa FlashcardService ile aynı yedek cümle kullanılır
            satirlar.Add(new[] { b.Id, b.Baslik, (++no).ToString(), t.Term, F(t.Score),
                tanim ?? $"{t.Term} kavramı bu bölümde açıklanmıştır.", KaynakAdi(guven.Kaynak),
                guven.NeedsReview ? "evet" : "hayir", "", "" });
        }
    }

    Csv.Yaz(cikti, new[] { "bolum_id", "bolum_baslik", "kart_no", "terim", "puan", "tanim", "tanim_kaynagi", "duzenleme_onerilir", "dogru", "not" }, satirlar);
    Console.WriteLine($"{bolumler.Count} bölümden {satirlar.Count} kart üretildi; {kalip} tanesinin tanımı gerçek bir tanım kalıbından (':', denir, adlandırılır, -dır/-dir) geldi.");
    Console.WriteLine($"Şimdi '{cikti}' dosyasındaki 'dogru' sütununu E/H ile doldurun (kart doğru ve işe yarar mı?).");
    return 0;
}

// ---------------------------------------------------------------- test-tablo
static async Task<int> TestTabloAsync(Dictionary<string, string> s)
{
    var bolumler = await Bolumler.OkuAsync(Gerekli(s, "bolumler"));
    var cikti = s.GetValueOrDefault("cikti", "testler.csv");
    var adet = int.TryParse(s.GetValueOrDefault("adet", "5"), out var a) ? Math.Clamp(a, 1, 20) : 5;
    var saglayici = s.GetValueOrDefault("saglayici", "zincir").ToLowerInvariant();

    using var logFactory = LoggerFactory.Create(b => b.AddSimpleConsole(o => o.SingleLine = true).SetMinimumLevel(LogLevel.Warning));
    var dogrulayici = new QuizValidator();
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
    var groq = new KatiGroqSoruUretici(http, dogrulayici,
        Options.Create(new GroqOptions { ApiKey = Environment.GetEnvironmentVariable("GROQ_API_KEY") ?? "", Model = "llama-3.3-70b-versatile" }),
        logFactory.CreateLogger<KatiGroqSoruUretici>());
    var ollama = new OllamaSoruUretici(http, dogrulayici, Options.Create(new OllamaOptions
    {
        Enabled = saglayici is "ollama" or "zincir",
        BaseUrl = Environment.GetEnvironmentVariable("OLLAMA_URL") ?? "http://localhost:11434",
        Model = Environment.GetEnvironmentVariable("OLLAMA_MODEL") ?? "llama3.1:8b"
    }), logFactory.CreateLogger<OllamaSoruUretici>());
    var zincir = new YedekliSoruUretici(groq, ollama, Options.Create(new YedekDavranisOptions()),
        logFactory.CreateLogger<YedekliSoruUretici>());

    IQuizGenerator uretici = saglayici switch
    {
        "groq" => groq,
        "ollama" => ollama,
        "mock" => new MockQuizGenerator(),
        "zincir" => zincir,
        _ => throw new ArgumentException("--saglayici zincir|groq|ollama|mock olmalı.")
    };

    var satirlar = new List<IReadOnlyList<string?>>();
    int gecen = 0;
    foreach (var b in bolumler)
    {
        IReadOnlyList<SesliAsistan.Business.DTOs.Learning.QuizQuestionGeneratedDto> sorular;
        string kaynak = saglayici;
        try
        {
            sorular = await uretici.GenerateAsync(b.Metin, adet);
            if (uretici == zincir) kaynak = zincir.SonKullanilanSaglayici ?? "?";
        }
        catch (SaglayiciKullanilamazException ex)
        {
            Console.Error.WriteLine($"{b.Id}: {ex.Message}");
            continue;
        }

        int no = 0;
        foreach (var q in sorular)
        {
            var d = dogrulayici.ValidateQuestion(q, b.Metin);
            if (d.IsValid) gecen++;
            string Sec(int i) => i < q.Options.Count ? q.Options[i] : "";
            satirlar.Add(new[] { b.Id, (++no).ToString(), kaynak, q.QuestionText, Sec(0), Sec(1), Sec(2), Sec(3),
                "ABCD"[Math.Clamp(q.CorrectOptionIndex, 0, 3)].ToString(), q.Explanation ?? "",
                d.IsValid ? "gecti" : "kaldi: " + d.ErrorMessage, "", "", "" });
        }
    }

    Csv.Yaz(cikti, new[] { "bolum_id", "soru_no", "saglayici", "soru", "A", "B", "C", "D", "dogru_secenek", "aciklama",
        "otomatik_dogrulama", "dogru_mu", "metne_dayali_mi", "not" }, satirlar);
    Console.WriteLine($"{bolumler.Count} bölümden {satirlar.Count} soru üretildi; otomatik doğrulamadan geçen: {gecen}.");
    Console.WriteLine($"Şimdi '{cikti}' dosyasında 'dogru_mu' ve 'metne_dayali_mi' sütunlarını E/H ile doldurun.");
    return 0;
}

// ---------------------------------------------------------------- puanla
static int Puanla(Dictionary<string, string> s)
{
    var md = new StringBuilder("# Hafta 6 – Yapay zekâ doğruluk özeti\n\n");
    md.AppendLine($"Oluşturma: {DateTime.Now:yyyy-MM-dd HH:mm}\n");
    md.AppendLine("| Ölçüt | Değer | Örnek sayısı |\n|---|---|---|");
    bool herhangi = false;

    if (s.TryGetValue("rouge", out var rougeYolu))
    {
        herhangi = true;
        foreach (var g in Csv.Oku(rougeYolu).GroupBy(r => r.GetValueOrDefault("uzunluk", "?")))
        {
            double Ort(string sutun) => g.Average(r => double.TryParse(r.GetValueOrDefault(sutun), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0);
            md.AppendLine($"| ROUGE-1 F1 ({g.Key}) | {F(Ort("rouge1_f1"))} | {g.Count()} |");
            md.AppendLine($"| ROUGE-L F1 ({g.Key}) | {F(Ort("rougeL_f1"))} | {g.Count()} |");
        }
    }

    if (s.TryGetValue("kartlar", out var kartYolu))
    {
        herhangi = true;
        var kartlar = Csv.Oku(kartYolu);
        var o = Puanlama.Hesapla(kartlar, "dogru");
        md.AppendLine($"| Bilgi kartı doğruluğu | {Yuzde(o.Oran)} | {o.Etiketli}/{o.Toplam} etiketli |");
        var kalip = kartlar.Where(k => k.GetValueOrDefault("tanim_kaynagi") == KaynakAdi(TanimKaynagi.Kalip)).ToList();
        var ok = Puanlama.Hesapla(kalip, "dogru");
        md.AppendLine($"| – tanımı kalıptan bulunan kartlar | {Yuzde(ok.Oran)} | {ok.Etiketli}/{ok.Toplam} etiketli |");
        md.AppendLine($"| Tanımı kalıptan bulunan kart oranı | {Yuzde(kartlar.Count == 0 ? null : (double)kalip.Count / kartlar.Count)} | {kartlar.Count} |");
    }

    if (s.TryGetValue("testler", out var testYolu))
    {
        herhangi = true;
        var testler = Csv.Oku(testYolu);
        var dogru = Puanlama.Hesapla(testler, "dogru_mu");
        var dayali = Puanlama.Hesapla(testler, "metne_dayali_mi");
        var otomatik = testler.Count(t => t.GetValueOrDefault("otomatik_dogrulama", "").StartsWith("gecti"));
        md.AppendLine($"| Test sorusu doğruluğu | {Yuzde(dogru.Oran)} | {dogru.Etiketli}/{dogru.Toplam} etiketli |");
        md.AppendLine($"| Metne dayalı soru oranı | {Yuzde(dayali.Oran)} | {dayali.Etiketli}/{dayali.Toplam} etiketli |");
        md.AppendLine($"| Otomatik doğrulamadan geçen | {Yuzde(testler.Count == 0 ? null : (double)otomatik / testler.Count)} | {testler.Count} |");
        foreach (var g in testler.GroupBy(t => t.GetValueOrDefault("saglayici", "?")))
            md.AppendLine($"| – {g.Key} ile üretilen soru doğruluğu | {Yuzde(Puanlama.Hesapla(g, "dogru_mu").Oran)} | {g.Count()} |");
    }

    if (!herhangi) throw new ArgumentException("En az birini verin: --rouge, --kartlar, --testler.");

    md.AppendLine("\n'-' değeri, o tabloda henüz insan etiketi olmadığı anlamına gelir.");
    var metin = md.ToString();
    Console.WriteLine(metin);
    if (s.TryGetValue("cikti", out var ciktiYolu))
    {
        File.WriteAllText(ciktiYolu, metin, new UTF8Encoding(false));
        Console.WriteLine($"Özet yazıldı: {Path.GetFullPath(ciktiYolu)}");
    }
    return 0;
}

static string KaynakAdi(TanimKaynagi k) => k switch
{
    TanimKaynagi.Kalip => "kalip",
    TanimKaynagi.TerimCumlesi => "terim_gecen_cumle",
    _ => "sabit_yedek"
};

// ---------------------------------------------------------------- icerik-kaybi (Hafta 7)
static async Task<int> IcerikKaybiAsync(Dictionary<string, string> s)
{
    var belgeler = Gerekli(s, "belge").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    var referanslar = Gerekli(s, "referans").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    if (belgeler.Length != referanslar.Length)
        throw new ArgumentException("--belge ve --referans aynı sayıda dosya içermeli.");
    var cikti = s.GetValueOrDefault("cikti", "icerik-kaybi.csv");

    var satirlar = new List<IReadOnlyList<string?>>();
    long toplamRef = 0, toplamEslesen = 0;
    for (int i = 0; i < belgeler.Length; i++)
    {
        List<Bolum> bolumler;
        try { bolumler = await Bolumler.OkuAsync(belgeler[i]); }
        catch (InvalidOperationException ex)
        {
            // Taranmış PDF gibi metin içermeyen belgeler kapsam dışı; genel orana katılmaz
            Console.WriteLine($"{Path.GetFileName(belgeler[i])}: metin çıkarılamadı, ölçüme katılmadı ({ex.Message})");
            satirlar.Add(new[] { Path.GetFileName(belgeler[i]), Path.GetFileName(referanslar[i]), "", "", "", "çıkarılamadı", ex.Message });
            continue;
        }
        // Uygulamanın sakladığı haliyle: bölüm başlıkları + içerikleri
        var cikarilan = string.Join("\n", bolumler.Select(b => b.Baslik + "\n" + b.Metin));
        var referans = IcerikKaybi.ReferansOku(referanslar[i]);
        var r = IcerikKaybi.Hesapla(referans, cikarilan);
        toplamRef += r.ReferansKelime;
        toplamEslesen += r.Eslesen;
        satirlar.Add(new[] { Path.GetFileName(belgeler[i]), Path.GetFileName(referanslar[i]), r.ReferansKelime.ToString(),
            r.CikarilanKelime.ToString(), r.Eslesen.ToString(), Yuzde(r.KayipOrani),
            string.Join(", ", r.EnCokKaybolan.Select(x => $"{x.Kelime}({x.Eksik})")) });
        Console.WriteLine($"{Path.GetFileName(belgeler[i])}: kayıp {Yuzde(r.KayipOrani)} ({r.ReferansKelime - r.Eslesen}/{r.ReferansKelime} kelime)");
    }
    Csv.Yaz(cikti, new[] { "belge", "referans", "referans_kelime", "cikarilan_kelime", "eslesen", "kayip", "en_cok_kaybolan" }, satirlar);
    var genel = toplamRef == 0 ? 0 : 1 - (double)toplamEslesen / toplamRef;
    Console.WriteLine($"Genel içerik kaybı: {Yuzde(genel)} (hedef < %5: {(genel < 0.05 ? "SAĞLANDI" : "SAĞLANMADI")})");
    Console.WriteLine($"Ayrıntılar: {Path.GetFullPath(cikti)}");
    return 0;
}

// ---------------------------------------------------------------- kalip-adaylari (Hafta 7)
static async Task<int> KalipAdaylariAsync(Dictionary<string, string> s)
{
    var depo = new JsonlKartDuzeltmeDeposu(Gerekli(s, "duzeltmeler"));
    var enAz = int.TryParse(s.GetValueOrDefault("en-az", "2"), out var n) ? Math.Max(1, n) : 2;
    var duzeltmeler = await depo.TumuAsync();
    var adaylar = KalipAdayCikarici.Cikar(duzeltmeler, enAz);
    Console.WriteLine($"{duzeltmeler.Count} düzeltmeden {adaylar.Count} kalıp adayı (en az {enAz} farklı terimde tekrar eden):");
    foreach (var a in adaylar)
        Console.WriteLine($"  \"... {a.Ifade}\"  {a.Sayi} terim  (ör. {string.Join(", ", a.OrnekTerimler)})");
    if (adaylar.Count == 0) Console.WriteLine("  Henüz aday yok; daha fazla düzeltme biriktikçe tekrar çalıştırın.");
    return 0;
}

record RougeReferanslari(string? Kisa, string? Orta, string? Detayli);
record RougeKaydi(string Id, string? Metin, RougeReferanslari? Referanslar, string? Baslik = null);
