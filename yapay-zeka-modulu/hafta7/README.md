# Hafta 7: Düşük güvenli kartlar, içerik kaybı, parçalı ses ve kota takibi

7. hafta raporunda Yunus'a düşen işlerin (İP3 ve İP5) kodu bu klasörde. Hafta 6 kütüphanesinin (`../hafta6`) üzerine kurulur. Ana projedeki (`src/`, `mobile/`) hiçbir dosya değiştirilmedi.

```
hafta7/
├── YapayZekaHafta7.sln                    # Hafta 6 projelerini de içerir
├── src/SesliAsistan.YapayZeka.Hafta7/
│   ├── Kartlar/   KartGuvenDegerlendirici, GuvenliKartUretici, JsonlKartDuzeltmeDeposu, KalipAdayCikarici
│   ├── Olcum/     IcerikKaybi
│   ├── Ses/       ParcaliSesServisi
│   ├── Kota/      KotaSayaci, KotaliTtsProvider, KotaliSoruUretici
│   └── YapayZekaHafta7Kaydi.cs            # services.AddYapayZekaHafta7(config)
└── tests/SesliAsistan.YapayZeka.Hafta7.Tests   # 37 xUnit testi
```

```bash
cd yapay-zeka-modulu/hafta7
dotnet test YapayZekaHafta7.sln
```

## 1. Düşük güvenli bilgi kartları

Hafta 6 ölçümüne göre tanım kalıbından gelen kartlar ile kalıp bulunamayıp terimin geçtiği bir cümleye düşen kartlar arasında belirgin bir doğruluk farkı var. Bu yüzden her kart için bir karar veriliyor:

| Tanım nereden geldi? | `NeedsReview` |
|---|---|
| Kalıp: `X: ...`, `... denir`, `... adlandırılır`, `... -dır/-dir/-tır` | `false` |
| Kalıp yok, terimin geçtiği en uzun cümle | `true` |
| Hiç cümle yok, sabit yedek cümle | `true` |

- `GuvenliKartUretici`, `FlashcardService` ile aynı adımlarla kart üretir ve her kartın `NeedsReview` değerini verir.
- Mobil uygulama `needsReview` alanını zaten okuyor ve "Düzenlemeniz önerilir" etiketini gösteriyor (`mobile/app/deste/[id].tsx`).
- **Düzeltmeler:** Kullanıcı bir kartı düzeltince etiket kalkar. Düzeltme `IKartDuzeltmeDeposu` ile bir JSONL dosyasına yazılır; dosyada yalnızca terim ve tanımlar tutulur, kullanıcı bilgisi tutulmaz.
- Biriken düzeltmelerden yeni kalıp adayları şu komutla çıkarılır:
  ```bash
  dotnet run --project ../hafta6/src/SesliAsistan.Degerlendirme -- kalip-adaylari --duzeltmeler storage/kart-duzeltmeleri.jsonl
  # 2 düzeltmeden 1 kalıp adayı:  "... ifade eder"  2 terim  (ör. Graf, Ağaç)
  ```
  Komut, birden fazla terimde tekrar eden ve henüz tanınmayan bitiş ifadelerini ("ifade eder", "anlamına gelir" gibi) listeler. Bir ifadenin `DefinitionMatcher` kalıplarına eklenip eklenmeyeceğine ekip karar verir.

## 2. Metin çıkarmada içerik kaybı (< %5)

```bash
dotnet run --project ../hafta6/src/SesliAsistan.Degerlendirme -- icerik-kaybi \
  --belge not1.pdf,not2.docx --referans not1.txt,not2.docx --cikti icerik-kaybi.csv
```

- **Hesap:** Referans metindeki kelimelerin, uygulamanın çıkardığı metinde (bölüm başlıkları ve içerikleri) bulunamayan oranı ölçülür. Kelime sırası önemli değildir.
- **Referans metin:** `.txt` ya da `.docx` olabilir. DOCX için metin, uygulamanın çıkarıcısından bağımsız olarak doğrudan `document.xml` dosyasından (tablolar dahil) okunur.
- Taranmış PDF gibi metin çıkarılamayan belgeler "çıkarılamadı" olarak yazılır ve genel orana katılmaz (OCR kapsam dışı).

**Örnek belgelerle ilk sonuç** (`hafta3/ornek-belgeler`, referans `ornek_ders_notu.docx`):

| Belge | Kayıp |
|---|---|
| ornek_ders_notu.docx | %0,0 (0/158 kelime) |
| ornek_ders_notu.pdf | %1,9 (3/158 kelime: "dersi", "hafta", "notları"; PDF'in üst başlık satırı) |
| taranmis.pdf | çıkarılamadı (taranmış PDF, kapsam dışı) |
| **Genel** | **%0,9, hedef < %5 sağlandı** |

> Bu örnek belgeler kısa ve ekip tarafından üretilmiş dosyalar. Rapordaki değer, gerçek ders notlarıyla bu komut çalıştırılarak elde edilmeli.

## 3. Uzun bölümlerde ilk ses parçasının hemen çalınması

`ParcaliSesServisi`:

- Metni cümle sınırlarından parçalara böler. **İlk parça kısa tutulur** (varsayılan 400 karakter) ki çabuk üretilsin; sonraki parçalar en fazla 2000 karakterdir.
- `BaslatAsync` **yalnızca ilk parçayı bekler** ve durumu döner. Kalan parçalar arka planda sırayla üretilip `IFileStorage` deposuna yazılır.
- Her parçanın durumu (`Bekliyor`, `Uretiliyor`, `Hazir`, `Hata`) ve depo anahtarı tutulur. Oynatıcı hazır parçaları sırayla kuyruğa ekler.
- Hata veren parça otomatik olarak 2 kez daha denenir. Yine olmazsa `Hata` durumunda kalır ve `YenidenDene` ile tekrar kuyruğa alınabilir.
- Aynı metin, ses ve hız için ikinci istek yeniden üretim yapmaz, mevcut durumu döner.
- Piper yedeği WAV döndürdüğünde parça `.wav` uzantısıyla saklanır.

## 4. Azure ve Groq kota takibi

`KotaSayaci` kullanımı dönem bazında (UTC) sayar. Sınırlar `Kota` ayarından değiştirilebilir:

| Servis | Varsayılan sınır | Dönem |
|---|---|---|
| Azure TTS (F0) | 500.000 karakter | Aylık |
| Groq | 1.000 istek (modele göre değişir, Groq konsolundan kontrol edin) | Günlük |

- **%80'e gelince** log'a uyarı yazılır.
- **%98'e gelince** birincil servis hiç çağrılmaz; doğrudan Hafta 6 yedeklerine (Piper, Ollama) geçilir. 429 hatası beklenmez.
- Servis yine de 429 dönerse o servis dönem sonuna kadar dolu sayılır.
- `Kota:DosyaYolu` verilirse sayaçlar dosyada saklanır; uygulama yeniden başlasa da sayım kaybolmaz.
- `IKotaSayaci.Durumlar()` güncel kullanımı döner; yönetim paneli için bir uç noktada gösterilebilir.

> Azure karakter sayımı SSML etiketleri çıkarılmış metinden yapılan bir tahmindir. Bu yüzden durdurma oranı %100'ün altında tutuldu.

## Uygulamaya bağlama (Kerim için)

Hafta 6'daki iki adım (proje başvurusu ve `AddYapayZekaYedekleri`) geçerli. Bunlara ek olarak:

1. `SesliAsistan.API.csproj` dosyasına şu proje başvurusunu ekleyin:
   ```xml
   <ProjectReference Include="..\..\yapay-zeka-modulu\hafta7\src\SesliAsistan.YapayZeka.Hafta7\SesliAsistan.YapayZeka.Hafta7.csproj" />
   ```
2. `Program.cs` dosyasına eklenecek satırlar:
   ```csharp
   builder.Services.AddBusiness(builder.Configuration);
   builder.Services.AddYapayZekaYedekleri(builder.Configuration);   // Hafta 6
   builder.Services.AddYapayZekaHafta7(builder.Configuration);      // Hafta 7 (kota sayaçlı zinciri kurar)
   ```
3. **`Flashcard` entity'sine `public bool NeedsReview { get; set; }` alanı ve migration.** Mobil uygulamanın beklediği `needsReview` alanı DTO'ya eklenir.
4. **`FlashcardService` içinde** kart üretimi için `IGuvenliKartUretici.Uret(section.Title, text)` kullanılır.
5. **Kart düzenleme** (`PUT flashcards/{id}`) sırasında:
   - `NeedsReview = false` yapılır.
   - Eski tanım farklıysa `IKartDuzeltmeDeposu.KaydetAsync(...)` çağrılır.
6. **`GET .../sections/{sid}/audio/parts` uç noktası** `IParcaliSesServisi.BaslatAsync(text, voice, speed)` sonucunu döner. Her parçanın dinlenebilmesi için parçanın `DepoAnahtari` değerini `IFileStorage.OpenReadAsync` ile akış olarak sunan bir uç nokta gerekir.
7. `appsettings.json` dosyasına şu bölümleri ekleyin:
   ```json
   "Kota": {
     "AzureKarakter": { "Sinir": 500000, "Donem": "Aylik" },
     "GroqIstek": { "Sinir": 1000, "Donem": "Gunluk" },
     "UyariOrani": 0.8,
     "DurdurmaOrani": 0.98,
     "DosyaYolu": "storage/kota.json"
   },
   "ParcaliSes": { "IlkParcaUzunlugu": 400, "ParcaUzunlugu": 2000, "YenidenDeneme": 2 },
   "KartDuzeltmeleri": { "DosyaYolu": "storage/kart-duzeltmeleri.jsonl" }
   ```
