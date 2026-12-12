// Hafta 9 inceleme aracı
//   dotnet run --project src/SesliAsistan.YapayZeka.Hafta9.Inceleme -- ozet ornek-metinler
//       Hafta 8 ve Hafta 9 kısa özetlerini karşılaştırır, paragraf başı/sonu cümlesi sayısını yazar.
//   GROQ_API_KEY=... dotnet run --project src/SesliAsistan.YapayZeka.Hafta9.Inceleme -- kart ornek-metinler --adet 6 --cikti kart_inceleme.md
//       Her metin için revize istemle kart üretir, elenen kartları ve nedenlerini yazar,
//       manuel inceleme için "Doğru mu? (E/H)" sütunlu bir Markdown tablosu oluşturur.
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SesliAsistan.Business.Options;
using SesliAsistan.Business.Speech;
using SesliAsistan.Entities.Enums;
using SesliAsistan.YapayZeka.Hafta7.Kartlar;
using SesliAsistan.YapayZeka.Hafta8.Kartlar;
using SesliAsistan.YapayZeka.Hafta8.Ozet;
using SesliAsistan.YapayZeka.Hafta9.Kartlar;
using SesliAsistan.YapayZeka.Hafta9.Ozet;

if (args.Length < 2 || (args[0] != "ozet" && args[0] != "kart"))
{
    Console.WriteLine("Kullanım: ozet <klasör> | kart <klasör> [--adet 6] [--cikti kart_inceleme.md]");
    return 1;
}

var dosyalar = Directory.GetFiles(args[1], "*.txt").OrderBy(f => f).ToList();
string? Arg(string ad) { var i = Array.IndexOf(args, ad); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }

if (args[0] == "ozet")
{
    var h8 = new KonumAgirlikliOzetleyici();
    var h9 = new ParagrafAgirlikliOzetleyici();
    int sinir8 = 0, sinir9 = 0, toplam = 0;
    foreach (var f in dosyalar)
    {
        var metin = File.ReadAllText(f);
        var cumleler = ParagrafAgirlikliOzetleyici.Cumlele(metin);
        bool SinirMi(string c) => cumleler.Any(x => x.Metin == c.Trim() && (x.ParagrafBasi || x.ParagrafSonu));
        var o8 = TextChunker.SplitIntoSentences(h8.Ozetle(metin, null, SummaryLength.Short));
        var o9 = TextChunker.SplitIntoSentences(h9.Ozetle(metin, null, SummaryLength.Short));
        sinir8 += o8.Count(SinirMi); sinir9 += o9.Count(SinirMi); toplam += o9.Count;

        Console.WriteLine($"== {Path.GetFileName(f)} ({cumleler.Count} cümle, {cumleler.Select(c => c.Paragraf).Distinct().Count()} paragraf)");
        foreach (var c in o8) Console.WriteLine($"  H8 {(SinirMi(c) ? "[P]" : "   ")} {c.Trim()}");
        foreach (var c in o9) Console.WriteLine($"  H9 {(SinirMi(c) ? "[P]" : "   ")} {c.Trim()}");
        foreach (var u in new[] { SummaryLength.Short, SummaryLength.Medium, SummaryLength.Detailed })
            Console.Write($"  {u}: {h9.Sec(cumleler, null, u).Count} cümle");
        Console.WriteLine();
    }
    Console.WriteLine($"\nKısa özette paragraf başı/sonu cümlesi ([P]): Hafta 8 {sinir8}/{toplam}, Hafta 9 {sinir9}/{toplam}");
    return 0;
}

// kart
var anahtar = Environment.GetEnvironmentVariable("GROQ_API_KEY") ?? "";
if (string.IsNullOrWhiteSpace(anahtar))
{
    Console.WriteLine("GROQ_API_KEY ortam değişkeni tanımlı değil.");
    return 1;
}
int adet = int.TryParse(Arg("--adet"), out var a) ? a : 6;
var cikti = Arg("--cikti") ?? "kart_inceleme.md";

using var loggerFactory = LoggerFactory.Create(b => b.AddConsole().SetMinimumLevel(LogLevel.Warning));
var model = new GroqKartModeli(new HttpClient(new KotaBeklemeIsleyici { InnerHandler = new HttpClientHandler() }) { Timeout = TimeSpan.FromMinutes(5) },
    Options.Create(new GroqOptions { ApiKey = anahtar, Model = Environment.GetEnvironmentVariable("GROQ_MODEL") ?? GroqKartModeli.VarsayilanModel }));
var kural = new GuvenliKartUretici(new TerimFiltresi(new KeyTermExtractor()), new GenisTanimEslestirici(new DefinitionMatcher()),
    new GenisKartGuvenDegerlendirici());

var md = new StringBuilder("# Bilgi kartı manuel incelemesi (revize istem)\n\n");
md.AppendLine("Her kart için son sütuna E (doğru, metne dayanıyor) ya da H (hatalı / bağlam dışı) yazın.\n");
md.AppendLine("| # | Belge | Ön yüz | Arka yüz | Kaynak alıntı | Doğru mu? (E/H) |");
md.AppendLine("|---|---|---|---|---|---|");
int no = 0, elenenToplam = 0;
var elenenSatirlari = new StringBuilder();

foreach (var f in dosyalar)
{
    var ad = Path.GetFileNameWithoutExtension(f);
    var bolum = new BolumIcerigi(Guid.NewGuid(), ad, File.ReadAllText(f));
    var servis = new KaynakliKartUretimServisi(new TekBolum(bolum), model, new KartDogrulayici(), kural,
        loggerFactory.CreateLogger<KaynakliKartUretimServisi>());
    var sonuc = await servis.UretAsync(Guid.NewGuid(), bolum.Id, adet);
    Console.WriteLine($"{ad}: {sonuc.Kartlar.Count} kart ({sonuc.Kaynak}), {sonuc.Elenenler.Count} elendi");

    foreach (var k in sonuc.Kartlar)
    {
        var arka = k.Alinti is null ? k.Back : k.Back[..k.Back.IndexOf("\n\nKaynak:", StringComparison.Ordinal)];
        md.AppendLine($"| {++no} | {ad} | {Hucre(k.Front)} | {Hucre(arka)} | {Hucre(k.Alinti ?? "(kural tabanlı)")} |  |");
    }
    foreach (var e in sonuc.Elenenler)
    {
        elenenToplam++;
        elenenSatirlari.AppendLine($"| {ad} | {Hucre(e.Kart.Front ?? "")} | {e.Neden} | {Hucre(e.Aciklama)} |");
    }
}

md.AppendLine($"\n## Doğrulamada elenen kartlar ({elenenToplam})\n");
md.AppendLine("| Belge | Ön yüz | Neden | Açıklama |");
md.AppendLine("|---|---|---|---|");
md.Append(elenenSatirlari);
File.WriteAllText(cikti, md.ToString());
Console.WriteLine($"\n{no} kart {cikti} dosyasına yazıldı. Rapordaki 30 kartlık inceleme için son sütunu doldurun.");
return 0;

static string Hucre(string s) => s.Replace("|", "\\|").Replace("\n", " ").Trim();

sealed class TekBolum(BolumIcerigi bolum) : IBolumOkuyucu
{
    public Task<BolumIcerigi?> OkuAsync(Guid belgeId, Guid bolumId, CancellationToken ct = default) =>
        Task.FromResult<BolumIcerigi?>(bolumId == bolum.Id ? bolum : null);
}

/// <summary>
/// Yalnızca inceleme aracı için: Groq 429 (dakikalık kota) dönerse Retry-After kadar (yoksa 20/40/60 sn) bekleyip
/// en fazla 3 kez yeniden dener. Böylece son belgeler kural tabanlı yedeğe düşmez.
/// </summary>
sealed class KotaBeklemeIsleyici : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage istek, CancellationToken ct)
    {
        if (istek.Content is not null) await istek.Content.LoadIntoBufferAsync();
        for (int deneme = 1; ; deneme++)
        {
            var yanit = await base.SendAsync(istek, ct);
            if ((int)yanit.StatusCode != 429 || deneme > 3) return yanit;
            var bekle = yanit.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(20 * deneme);
            if (bekle > TimeSpan.FromSeconds(90)) bekle = TimeSpan.FromSeconds(90);
            yanit.Dispose();
            Console.WriteLine($"  Groq 429: {bekle.TotalSeconds:0} sn bekleniyor ({deneme}/3)...");
            await Task.Delay(bekle, ct);
        }
    }
}
