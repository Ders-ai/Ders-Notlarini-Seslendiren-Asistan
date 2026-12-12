# Hafta 9: Bilgi kartı istem mühendisliği ve paragraf ağırlıklı kısa özet

Bu klasör Hafta 6, 7 ve 8 kütüphanelerinin üzerine kuruludur. Ana projedeki (`src/`, `mobile/`) hiçbir dosya değiştirilmedi.

```
hafta9/
├── YapayZekaHafta9.sln                        # Hafta 6–8 projelerini de içerir
├── ornek-metinler/                            # 5 test belgesi (3 paragraf, 15 cümle)
├── src/SesliAsistan.YapayZeka.Hafta9/
│   ├── Kartlar/  KartIstemi, KartDogrulayici, GroqKartModeli,
│   │             KaynakliKartUretimServisi (FlashcardGenerationService)
│   ├── Ozet/     ParagrafAgirlikliOzetleyici (SummarizationService)
│   └── YapayZekaHafta9Kaydi.cs                # services.AddYapayZekaHafta9(config)
├── src/SesliAsistan.YapayZeka.Hafta9.Inceleme # özet karşılaştırma ve 30 kartlık inceleme aracı
└── tests/SesliAsistan.YapayZeka.Hafta9.Tests  # 8 xUnit testi
```

```bash
cd yapay-zeka-modulu/hafta9
dotnet test YapayZekaHafta9.sln
```

## 1. Bilgi kartı istem mühendisliği

8. haftadaki değerlendirmede GenAI ile üretilen kartların arka yüzünde metinde geçmeyen bilgiler görüldü. `KartIstemi.SistemIstemi` üç kural getirir:

| Kural | İstemdeki ifade | Kodda kontrol (`KartDogrulayici`) |
|---|---|---|
| Kaynak kısıtlama | "Yalnızca verilen bölüm metninden üret, dış bilgi ekleme." | Arka yüzdeki anlamlı kelime köklerinin en az %70'i bölüm metninde geçmeli. Metinde olmayan bir sayı (tarih, yüzde vb.) varsa kart reddedilir. |
| Ön yüz sınırı | "Ön yüz en fazla 12 kelime olsun." | 12 kelimeyi aşan ön yüz reddedilir. |
| Alıntı zorunluluğu | "quote alanına ... cümleyi HARFİ HARFİNE kopyala. Alıntı zorunludur." | Alıntı boşsa ya da metinde birebir geçmiyorsa kart reddedilir. Büyük/küçük harf, tırnak ve boşluk farkı önemsenmez. |

Modele yalnızca kuralları söylemek yetmez, model bunlara her zaman uymaz. Bu yüzden her kart cevap geldikten sonra kodda da kontrol edilir. Geçen kartların arka yüzüne kaynak cümle eklenir:

```
Her düğümün sonraki düğümün adresini tuttuğu yapıdır.

Kaynak: “Bağlı liste, her düğümün bir sonraki düğümün adresini tuttuğu yapıdır.”
```

**`KaynakliKartUretimServisi.UretAsync(belgeId, bolumId, adet)`** (raporlardaki adıyla FlashcardGenerationService):
- Boş (`Guid.Empty`) kimlikte ya da 1–20 dışındaki kart sayısında `BusinessValidationException` (400) atar. Bölüm bulunamazsa `NotFoundException` (404) atar. Bu durumlarda GenAI'ye hiç gidilmez.
- Groq'a ulaşılamazsa, kota dolarsa (Hafta 7 kota sayacı) ya da hiçbir kart doğrulamadan geçemezse Hafta 7–8'in kural tabanlı kartlarına döner (`Kaynak = KuralTabanli`).
- Elenen kartlar ve nedenleri sonuçta (`Elenenler`) döner ve loglanır.
- Sıcaklık 0,2'dir, Hafta 6'daki test sorularında 0,3 idi. Daha düşük sıcaklık modelin metne daha sadık kalmasını sağlar.

## 2. Kısa özet: paragraf başı/sonu %20 bonus

Hafta 8'deki `KonumAgirlikliOzetleyici` yalnızca bölümün ilk cümlelerini öne çıkarıyordu. Bu yüzden paragrafların sonundaki toparlayıcı cümleler değil, ortadaki ayrıntı cümleleri seçilebiliyordu. `ParagrafAgirlikliOzetleyici` metni paragraflara ayırır. Boş satır yoksa her satır bir paragraf sayılır. Cümle puanı şöyle hesaplanır:

```
temel = TextRank / en yüksek TextRank + bölüm ilk cümlesi (+0,6) + başlık ağırlığı (×0,5)
puan  = temel × 1,20   (paragrafın ilk ya da son cümlesiyse)
puan  = temel           (diğer cümleler)
```

Üç uzunluk aynı sıralamadan farklı sayıda cümle alır: kısa %10, orta %20, detaylı %35. Bu yüzden kısa özetteki her cümle orta özette, orta özetteki her cümle de detaylı özette bulunur. Boş ya da yalnızca boşluk içeren metinde boş özet döner.

**Beş test belgesiyle karşılaştırma** (`ornek-metinler/`, kısa özet):

```bash
dotnet run --project src/SesliAsistan.YapayZeka.Hafta9.Inceleme -- ozet ornek-metinler
```

| Belge | Hafta 8 kısa özetin 2. cümlesi | Hafta 9 kısa özetin 2. cümlesi |
|---|---|---|
| Veri yapıları | ayrıntı (ekleme/silme kolaylığı) | aynı |
| İşletim sistemleri | ayrıntı (hazır süreçler sırada bekler) | **paragraf başı** (süreç durumları) |
| Bilgisayar ağları | paragraf sonu | aynı |
| Veritabanı | ayrıntı (tablolara ayırma) | **paragraf başı** (birinci normal form) |
| Algoritma karmaşıklığı | ayrıntı (birleştirme sıralaması) | aynı |
| **Paragraf başı/sonu cümlesi** | **6/10** | **8/10** |

Kısa, orta ve detaylı özet her belgede sırasıyla 2, 3 ve 6–7 cümle oldu. Kısa ⊆ orta ⊆ detaylı ilişkisi beş belgenin hepsinde sağlandı (test `KisaOrtaDetayliOzetBesBelgedeTutarli`).

> **Dikkat:** Beş belge ders notu biçiminde benim yazdığım örnek metinlerdir. Sonuç yönü gösterir; ekibin kendi notlarıyla aynı komut çalıştırılarak doğrulanmalıdır.

## 3. 30 kartlık manuel inceleme

**Sonuç ([`kart_inceleme.md`](kart_inceleme.md)):** `openai/gpt-oss-120b` modeliyle 5 belgeden 30 kart üretildi. 30 kartın hepsi GenAI'den geldi ve doğrulamada hiçbir kart elenmedi. Kartların 28'i doğru bulundu (%93). Metinde olmayan bilgi (halüsinasyon) içeren kart çıkmadı. Hatalı bulunan 2 kartın sorunu şu:
- **12. kart:** Soru "nasıl çalışır" diye soruyor ama cevap çalışma biçimini anlatmıyor. Soru ile cevap uyuşmuyor.
- **24. kart:** Alıntı "Bu işleme…" diye başlıyor. Bağlam olmadan neyin kastedildiği anlaşılmıyor.

İkisi de dış bilgi hatası değil, soru kalitesi sorunu. Gelecek çalışma olarak alıntının "Bu/Şu …" ile başlamaması istemde kural yapılabilir.

Komut:

```bash
GROQ_API_KEY=gsk_... dotnet run --project src/SesliAsistan.YapayZeka.Hafta9.Inceleme -- kart ornek-metinler --adet 6 --cikti kart_inceleme.md
```

Komut beş belgenin her birinden 6 kart üretir, yani toplam 30 kart. `kart_inceleme.md` dosyasında her kart için "Doğru mu? (E/H)" sütunu vardır. Doğrulamada elenen kartlar ve nedenleri ayrı bir tabloda listelenir. Rapordaki sonuç bu tablo doldurulduktan sonra yazılmalıdır. Kendi ders notlarınızı denemek için `.txt` dosyalarını bir klasöre koyup klasör adını verin.

## 4. Testler (8 senaryo)

| Test sınıfı | Senaryo | Doğrulanan davranış |
|---|---|---|
| `KartUretimTests` | `Istem_KaynakKisitlamaKosulunuVeKurallariIcerir` | İstemde kaynak kısıtlama, 12 kelime ve alıntı kuralları var; bölüm metni isteme gidiyor |
| | `DisBilgiUretenKartReddedilir_...` | Metinde olmayan tarih/isim ya da kavram içeren kart reddediliyor; hepsi elenirse kural tabanlı kartlara dönülüyor |
| | `OnYuzOnIkiKelimeSiniriniAsanKartReddedilir` | 12 kelime kabul, 13 kelime ret |
| | `ArkaYuzdeKaynakAlintisiZorunlu` | Alıntısız ve metinde olmayan alıntılı kart reddediliyor; geçen kartın arka yüzü alıntıyla bitiyor |
| | `GecersizBolumIdIleIstekReddedilir` | Boş kimlik 400, bilinmeyen bölüm ya da belge 404; GenAI'ye gidilmiyor |
| `OzetTests` | `ParagrafBasiVeSonuCumleleriYuzdeYirmiBonusAlir` | Paragraf başı/sonu puanı tam ×1,20; beş belgede kısa özete giren paragraf başı/sonu cümlesi bonusla artıyor |
| | `KisaOrtaDetayliOzetBesBelgedeTutarli` | Beş belgede kısa ⊆ orta ⊆ detaylı, cümle sayıları artan, sıra korunuyor |
| | `BosMetinKorumasi` | Boş, yalnızca boşluk ve `null` metinde boş özet; tek cümle olduğu gibi dönüyor |

GenAI testlerde sahte bir modelle (`IKartModeli`) çalışır, gerçek API çağrılmaz.

## Uygulamaya bağlama (Kerim için)

1. `SesliAsistan.API.csproj` dosyasına Hafta 9 proje başvurusunu ekleyin. Bu başvuru Hafta 8'in yerine geçer, Hafta 6–8 dolaylı olarak gelir:
   ```xml
   <ProjectReference Include="..\..\yapay-zeka-modulu\hafta9\src\SesliAsistan.YapayZeka.Hafta9\SesliAsistan.YapayZeka.Hafta9.csproj" />
   ```
2. `Program.cs` dosyasında Hafta 8 satırının arkasına şu satırı ekleyin:
   ```csharp
   builder.Services.AddYapayZekaHafta8(builder.Configuration);      // Hafta 8
   builder.Services.AddYapayZekaHafta9(builder.Configuration);      // Hafta 9
   ```
   Bu satır `ITextRankSummarizer` ve `IBaslikliOzetleyici` kayıtlarını paragraf ağırlıklı özetleyiciyle değiştirir. Bu yüzden `SummaryService` kodu değişmeden iyileşir.
3. `FlashcardService.CreateFromSectionAsync` içinde belge sahipliği kontrol edildikten sonra kartlar şöyle üretilebilir:
   ```csharp
   var sonuc = await _kartUretimi.UretAsync(documentId, sectionId, 10, ct);
   foreach (var k in sonuc.Kartlar)
       deck.Cards.Add(new Flashcard { Front = k.Front, Back = k.Back, OrderIndex = k.OrderIndex });
   ```
   Hafta 7'de önerilen `Flashcard.NeedsReview` alanı eklendiyse `NeedsReview = k.NeedsReview` de atanabilir. GenAI kartlarında bu değer `false`, kural tabanlı kartlarda Hafta 7'nin kararıdır.
   `IKaynakliKartUretimServisi` scoped kayıtlıdır, bölümü `IGenericRepository<DocumentSection>` ile okur. Groq anahtarı mevcut `Groq:ApiKey` ayarından alınır. Yeni uç nokta, tablo ya da migration gerekmez.
4. **Groq modeli:** Groq, `llama-3.3-70b-versatile` modelini 16 Ağustos 2026'da kapattı. `appsettings.json` dosyasındaki `Groq:Model` ve `GroqOptions.Model` varsayılanı hâlâ bu modeli gösteriyor. Bu değer `openai/gpt-oss-120b` yapılmazsa bilgi kartları her seferinde kural tabanlı yedeğe düşer. Uygulamanın test sorusu üreticisi (`GroqQuizGenerator`) de aynı nedenle çalışmaz.

## Rapor için önerilen metin (İP3 ve İP5 satırları)

- **İP3 (Metin Ayrıştırma ve NLP):**
  - TextRank kısa özetine paragraf başı ve sonu cümleleri için %20 konum bonusu eklendi.
  - Kısa, orta ve detaylı özetlerin tutarlılığı beş test belgesiyle doğrulandı.
  - Beş belgede kısa özete giren paragraf başı/sonu cümlesi 6/10'dan 8/10'a çıktı.
- **İP5 (TTS ve GenAI Entegrasyonları):**
  - Bilgi kartı istemine üç kural eklendi: kaynak kısıtlama ("Yalnızca verilen bölüm metninden üret, dış bilgi ekleme"), en fazla 12 kelimelik ön yüz ve zorunlu kaynak alıntısı.
  - Model cevabı kodda da doğrulanıyor; kurala uymayan kart reddediliyor.
  - Revize istemle üretilen 30 kartın manuel incelemesinde 28'i doğru bulundu (%93).
  - Metin dışı bilgi içeren kart gözlenmedi. Hatalı 2 kartta soru ile cevap tam örtüşmüyordu.
  - 8 yeni birim testi yazıldı.
  - Demo videosu seslendirildi.
