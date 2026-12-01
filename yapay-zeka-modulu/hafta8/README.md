# Hafta 8: Okunan cümleyi vurgulama, daha doğru kartlar, daha iyi kısa özet, çevrimdışı dinleme

Bu klasör Hafta 6 ve Hafta 7 kütüphanelerinin üzerine kuruludur. Ana projedeki (`src/`, `mobile/`) hiçbir dosya değiştirilmedi.

```
hafta8/
├── YapayZekaHafta8.sln                   # Hafta 6 ve 7 projelerini de içerir
├── src/SesliAsistan.YapayZeka.Hafta8/
│   ├── Vurgulama/   CumleZamanlayici, SesSuresi, YedekliZamanlamaliTts, AzureSdkKonusmaIstemcisi,
│   │                VurgulamaliParcaliSesServisi
│   ├── Kartlar/     TerimFiltresi, GenisTanimEslestirici, GenisKartGuvenDegerlendirici
│   ├── Ozet/        KonumAgirlikliOzetleyici
│   ├── Cevrimdisi/  IndirmePaketiServisi
│   └── YapayZekaHafta8Kaydi.cs           # services.AddYapayZekaHafta8(config)
└── tests/SesliAsistan.YapayZeka.Hafta8.Tests   # 47 xUnit testi
```

```bash
cd yapay-zeka-modulu/hafta8
dotnet test YapayZekaHafta8.sln
```

## 1. Okunan cümleyi vurgulama

Azure'un REST API'si kelimelerin seste ne zaman okunduğunu vermez. Bu yüzden ücretsiz **Azure Speech SDK** (`Microsoft.CognitiveServices.Speech`) kullanıldı. SDK'nin `WordBoundary` olayı her kelimenin seste başladığı anı bildirir. Aynı F0 anahtarıyla ve aynı ses biçimiyle (24 kHz, 48 kbit/s MP3) çalışır.

- **Eşleme:** `CumleZamanlayici` kelime zamanlarını cümlelere eşler. Her ses parçası için şöyle bir sonuç çıkar:
  ```json
  { "sentences": [ { "index": 0, "text": "Dizi ardışık bir yapıdır.", "startMs": 0, "endMs": 1900 }, ... ],
    "durationMs": 6600, "estimated": false }
  ```
  `SesZamanlamasi.CumleBul(konumMs)` oynatıcının o anki konumunda okunan cümleyi verir. Mobilde aynı hesap tek satırla yapılabilir.
- **Yedekle çalışma:** Azure anahtarı yoksa, kota dolmak üzereyse (Hafta 7 kota sayacı) ya da SDK hata verirse ses mevcut yedek zinciriyle (Piper/mock) üretilir. Bu durumda zamanlama, sesin gerçek süresinden (`SesSuresi` MP3 ve WAV başlıklarını okur) cümle uzunluklarına göre **tahmin edilir** ve `"estimated": true` döner.
- **Parçalı sesle birlikte çalışma:** `VurgulamaliParcaliSesServisi`, Hafta 7'deki parçalı ses servisinin yerine geçer. Her parça üretilirken zamanlaması da hesaplanır ve depoya parçanın yanına `.json` olarak yazılır.

## 2. Daha doğru bilgi kartları

**Terim filtresi (`TerimFiltresi`)** şu adayları kart olmaktan çıkarır:
- Fiil çekimleri: "çalışırken", "inceleyelim", "karşılaştırır", "kullanılarak", "gösterilmektedir".
- Ek-fiil alan kelimeler: "biçimidir".
- Genel ders kelimeleri: "hafta", "notları", "konuyu", "öğrenciler".

Çok kelimeli bir adayın herhangi bir kelimesi fiil ya da genel kelimeyse aday elenir ("konuyu çalışırken"). "değişken", "mantık", "matematik", "prototip" gibi gerçek terimler elenmez; testlerde ayrıca kontrol ediliyor.

**Yeni tanım kalıpları (`GenisTanimEslestirici`):** "ifade eder", "anlamına gelir", "olarak bilinir", "olarak tanımlanır", "demektir".
- Uygulamanın eşleştiricisi "-dır/-dir" ekine takılıp "Graf konusu önemlidir." gibi tanım olmayan cümleleri tanım sanabiliyordu.
- Yeni sıralama: önce güçlü kalıplar (`X: ...`, "denir", "adlandırılır"), sonra yeni kalıplar, en son uygulamanın eski sonucu.
- Yeni kalıplardan gelen kartlar "Düzenlemeniz önerilir" etiketi almaz.

## 3. Daha iyi kısa özet

`KonumAgirlikliOzetleyici`, uygulamadaki TextRank ile aynı benzerlik hesabını, uzunluk oranlarını ve bağlam kuralını kullanır. Tek fark cümle puanıdır:

```
puan = TextRank / en yüksek TextRank + konum ağırlığı + başlık ağırlığı
konum: 1. cümle +0,6 · 2. ve 3. cümle +0,25      başlık: başlık kelimelerinin cümlede geçme oranı × 0,5
```

Ağırlıklar sıfırlanınca sonuç uygulamadaki özetleyiciyle birebir aynıdır (testte kontrol ediliyor). Özetleyici, başlığı da alan `IBaslikliOzetleyici.Ozetle(metin, baslik, uzunluk)` yöntemini sunar.

## 4. Çevrimdışı dinleme

`IndirmePaketiServisi.OlusturAsync(anahtar, baslik)`, bölümün tüm ses parçaları hazır olunca indirme paketini (manifest) döndürür. Parçalar hâlâ üretiliyorsa `UretimSuruyor`, bazı parçalar üretilemediyse `ParcaHatali` döner.

```json
{ "version": 1, "key": "…", "title": "Bağlı Listeler", "sizeBytes": 1843200, "sizeMb": 1.8, "durationMs": 307200, "minutes": 6,
  "parts": [ { "index": 0, "storageKey": "audio/parts/…/….mp3", "fileName": "…_000.mp3", "contentType": "audio/mpeg",
               "sizeBytes": 14400, "sha256": "…", "durationMs": 2400, "timing": { "sentences": [ … ] } } ] }
```

Telefon her parçayı indirir, boyutunu ve SHA-256 değerini paketle karşılaştırır. `IndirmePaketiServisi.Dogrula`, aynı kontrolün C# hâlidir ve bozuk ya da eksik parçaların sıra numaralarını döndürür. Paket cümle zamanlamalarını da içerdiği için vurgulama internet olmadan da çalışır. `sizeMb` ve `minutes` alanları mobildeki `DownloadItem` tipindeki adlarla aynıdır.

## Ölçüm (Hafta 6 aracıyla)

```bash
cd ../hafta6
dotnet run --project src/SesliAsistan.Degerlendirme -- rouge --veri referanslar.json            # mevcut
dotnet run --project src/SesliAsistan.Degerlendirme -- rouge --veri referanslar.json --surum 8 # Hafta 8
dotnet run --project src/SesliAsistan.Degerlendirme -- kart-tablo --bolumler not.docx --surum 8
```

**Örnek verilerle ilk sonuçlar:**

| Ölçüt | Mevcut | Hafta 8 |
|---|---|---|
| ROUGE-1 F1, kısa özet | 0,000 | **0,424** |
| ROUGE-1 F1, orta özet | 0,131 | **0,300** |
| ROUGE-1 F1, detaylı özet | 0,454 | 0,438 |
| Bilgi kartı sayısı (`ornek_ders_notu.docx`) | 80 | 67 (fiil ve genel kelimeler elendi) |
| Tanımı kalıptan gelen kart oranı | %45 (36/80) | %52 (35/67) |

> **Dikkat:** ROUGE değerleri tek bir örnek metinden ve ekibin değil benim yazdığım biçim örneği referanslardan geliyor. Sadece yönü gösterir; rapora girecek sayı, ekibin referans özetleriyle ölçülmeli. Kart doğruluğu yüzdesi için de `kart-tablo --surum 8` çıktısının E/H ile etiketlenmesi gerekir.

## Uygulamaya bağlama (Kerim için)

1. `SesliAsistan.API.csproj` dosyasına Hafta 8 proje başvurusunu ekleyin:
   ```xml
   <ProjectReference Include="..\..\yapay-zeka-modulu\hafta8\src\SesliAsistan.YapayZeka.Hafta8\SesliAsistan.YapayZeka.Hafta8.csproj" />
   ```
2. `Program.cs` dosyasında kayıt satırları bu sırayla olmalı:
   ```csharp
   builder.Services.AddBusiness(builder.Configuration);
   builder.Services.AddYapayZekaYedekleri(builder.Configuration);   // Hafta 6
   builder.Services.AddYapayZekaHafta7(builder.Configuration);      // Hafta 7
   builder.Services.AddYapayZekaHafta8(builder.Configuration);      // Hafta 8
   ```
   Bu kayıt şunları yeni sürümlerle değiştirir: `IKeyTermExtractor`, `IDefinitionMatcher`, `ITextRankSummarizer`, `IParcaliSesServisi`. Bu yüzden `FlashcardService` ve `SummaryService` kod değişmeden iyileşir.
3. `SummaryService` içinde başlık da kullanılsın isterseniz `IBaslikliOzetleyici.Ozetle(text, section.Title, length)` çağırın.
4. Yeni uç noktalar:
   - `GET .../sections/{sid}/audio/parts/{index}/timing` → `ICumleZamanlamaDeposu.Zamanlama(anahtar, index)`
   - `GET .../sections/{sid}/audio/download` → `IIndirmePaketiServisi.OlusturAsync(anahtar, section.Title)`. `UretimSuruyor` için 202 döndürün.
5. Speech SDK, Linux sunucuda `libssl` ve `libasound2` paketlerini ister. Docker imajına `apt-get install -y libssl3 libasound2` ekleyin. Eksik olursa SDK hata verir ve Piper yedeği ile tahmini zamanlama kullanılır.

## Rapor için önerilen metin (İP3 ve İP5 satırları)

- **İP3 (Metin Ayrıştırma ve NLP):**
  - Anahtar terim çıkarıcıya fiil ve genel kelime filtresi eklendi.
  - Hafta 7'deki kullanıcı düzeltmelerinden gelen yeni tanım kalıpları ("ifade eder", "anlamına gelir", "olarak bilinir" vb.) eşleştiriciye eklendi.
  - Kısa özet için TextRank'e konum ve başlık ağırlığı eklendi.
  - Ölçüm aracına önce/sonra karşılaştırması eklendi.
- **İP5 (TTS ve GenAI Entegrasyonları):**
  - Azure Speech SDK'nin kelime sınırı olaylarıyla okunan cümlenin zamanlaması çıkarıldı; yedek TTS'te zamanlama ses süresinden tahmin ediliyor.
  - Çevrimdışı dinleme için SHA-256 doğrulamalı ve cümle zamanlamalı indirme paketi hazırlandı.
