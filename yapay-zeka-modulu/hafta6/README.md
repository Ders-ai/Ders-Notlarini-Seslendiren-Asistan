# Hafta 6: Yapay zekâ doğruluk ölçümü ve yedek servisler

Bu klasör, uygulamanın yapay zekâ kısmına iki şey ekler:

1. **Yedek servisler.** Ücretsiz kotalar dolduğunda ya da internet olmadığında uygulama durmaz.
   - Seslendirme: **Azure → Piper** (yerel, ücretsiz, çevrimdışı)
   - Test sorusu üretimi: **Groq → Ollama** (yerel) **→ sahte üretici**
2. **Doğruluk ölçüm aracı (`degerlendirme`).** Özet, bilgi kartı ve test sorularının ne kadar doğru olduğunu ölçer, rapora girecek tabloyu üretir.

```
hafta6/
├── YapayZekaHafta6.sln
├── src/SesliAsistan.YapayZeka/        # Kütüphane: yedekler + ROUGE/CSV/puanlama
│   ├── Yedekler/                      # PiperTtsProvider, YedekliTtsProvider, KatiGroqSoruUretici,
│   │                                  # OllamaSoruUretici, YedekliSoruUretici, SoruJson
│   ├── Olcum/                         # Rouge, Csv, Puanlama
│   └── YapayZekaYedekKaydi.cs         # services.AddYapayZekaYedekleri(config)
├── src/SesliAsistan.Degerlendirme/    # Komut satırı ölçüm aracı
├── tests/SesliAsistan.YapayZeka.Tests # 45 xUnit testi
└── ornek-veri/                        # Referans özet dosyasının biçim örneği
```

Kütüphane, ana projedeki `SesliAsistan.Business` katmanına başvurur ve onun arayüzlerini (`ITtsProvider`, `IQuizGenerator`, `IQuizValidator`, `TextRankSummarizer`, `KeyTermExtractor`, `DefinitionMatcher`) kullanır. Ana projedeki hiçbir dosya değiştirilmedi.

## Derleme ve test

```bash
cd yapay-zeka-modulu/hafta6
dotnet test YapayZekaHafta6.sln
```

## 1. Yedek servisler

### Nasıl çalışır?

**Seslendirme (`YedekliTtsProvider`)**
- Azure çalışıyorsa Azure kullanılır, Piper hiç çağrılmaz.
- Azure kota (429) ya da servis hatası verir, ağa ulaşılamaz veya zaman aşımı olursa ses Piper ile üretilir. Sonraki **10 dakika** boyunca Azure denenmez, doğrudan Piper kullanılır. Süre `YapayZekaYedek:BirincilBeklemeDakika` ile değiştirilebilir.
- Azure anahtarı hiç tanımlı değilse ve Piper açıksa doğrudan Piper kullanılır. Mevcut Azure sınıfı bu durumda sessiz (sahte) ses döndürüyordu.
- Kullanıcı isteği iptal ederse yedeğe geçilmez.
- Piper SSML anlamadığı için SSML düz metne çevrilir. Hız `--length_scale = 1 / hız` ile uygulanır.
- Piper WAV üretir. `ffmpeg` kuruluysa WAV, Azure ile aynı biçimde MP3'e çevrilir; `TtsService` dosyaları `.mp3` olarak sakladığı için bu gereklidir. ffmpeg yoksa WAV döner ve log'a uyarı yazılır.

**Test soruları (`YedekliSoruUretici`)**
- Sıra: Groq → Ollama → sahte üretici.
- Bir sağlayıcı istenenden az geçerli soru üretirse eksik sorular aynı sağlayıcıdan **en fazla 2 kez** yeniden istenir ("şu sorulardan farklı üret" denerek). Tekrar eden sorular atılır.
- Hiçbir gerçek sağlayıcı soru üretemezse sahte üreticiye düşülür. Gerçek sorular ile sahte sorular **karıştırılmaz**.
- Groq ve Ollama aynı Türkçe istemi (prompt) ve aynı eleme kurallarını kullanır:
  - JSON bozuksa ya da kod bloğu içinde gelirse çözülmeye çalışılır, olmuyorsa boş liste döner.
  - İngilizce görünen sorular elenir. Küçük yerel modeller bunu sık yapar.
  - `QuizValidator` ile 4 farklı seçenek, geçerli doğru cevap indeksi ve metne dayanak kontrolü yapılır.

> **Neden yeni bir Groq istemcisi?** Mevcut `GroqQuizGenerator` 429 dahil her hatada sessizce sahte sorulara dönüyor. Bu yüzden kotanın dolduğu anlaşılamıyor ve Ollama'ya geçilemiyor. `KatiGroqSoruUretici` aynı isteği gönderir, ama hata olduğunda `SaglayiciKullanilamazException` atar.

### Uygulamaya bağlama (Kerim için)

Kütüphane Business katmanına başvurduğu için kayıt API projesinde yapılır. İki küçük değişiklik gerekiyor:

1. `src/SesliAsistan.API/SesliAsistan.API.csproj` dosyasına şu proje başvurusunu ekleyin:
   ```xml
   <ProjectReference Include="..\..\yapay-zeka-modulu\hafta6\src\SesliAsistan.YapayZeka\SesliAsistan.YapayZeka.csproj" />
   ```
2. `src/SesliAsistan.API/Program.cs` dosyasında `AddBusiness` satırının **hemen altına** şu satırı ekleyin:
   ```csharp
   builder.Services.AddYapayZekaYedekleri(builder.Configuration); // using SesliAsistan.YapayZeka;
   ```
   Bu satır mevcut `ITtsProvider` ve `IQuizGenerator` kayıtlarını yedekli sürümlerle değiştirir. `KayitTests` bunu test eder.

3. `appsettings.json` dosyasına şu ayarları ekleyin. Yedekler varsayılan olarak **kapalıdır**; açılmadıkça davranış değişmez:
   ```json
   "Piper": {
     "Enabled": false,
     "ExecutablePath": "piper",
     "ModelPath": "models/tr_TR-dfki-medium.onnx",
     "FfmpegPath": "ffmpeg",
     "TimeoutSeconds": 60
   },
   "Ollama": {
     "Enabled": false,
     "BaseUrl": "http://localhost:11434",
     "Model": "llama3.1:8b",
     "TimeoutSeconds": 120
   },
   "YapayZekaYedek": { "BirincilBeklemeDakika": 10, "EksikSoruYenidenDeneme": 2 }
   ```

### Yerel kurulum

- **Piper:** https://github.com/rhasspy/piper adresinden işletim sisteminize uygun sürümü indirin. Türkçe ses modeli olarak `tr_TR-dfki-medium` (`.onnx` ve `.onnx.json`) yeterlidir.
- **Ollama:** https://ollama.com adresinden kurun, ardından `ollama pull llama3.1:8b` çalıştırın. Türkçe sonuçlar zayıf kalırsa `qwen2.5:7b` ya da `gemma2:9b` denenebilir. Model adı ayardan değiştirilir.

## 2. Doğruluk ölçüm aracı

```bash
cd yapay-zeka-modulu/hafta6
dotnet run --project src/SesliAsistan.Degerlendirme -- yardim
```

| Komut | Ne yapar |
|---|---|
| `rouge --veri referanslar.json [--kok evet/hayir]` | Uygulamanın TextRank özetini (kısa, orta, detaylı) ekibin elle yazdığı referans özetlerle karşılaştırır. ROUGE-1 ve ROUGE-L F1 değerlerini verir. Türkçe ekler yüzünden varsayılan olarak kelimeler F5 köküyle eşleştirilir ("hücrenin" = "hücre"). |
| `kart-tablo --bolumler belge.pdf/.docx/.json` | Bilgi kartlarını uygulamanın kendi kodu ile üretir ve `kartlar.csv` dosyasına yazar. Tanımın kaynağını da gösterir: `kalip` (gerçek tanım kalıbı), `terim_gecen_cumle` (kalıp yok, terimin geçtiği en uzun cümle) ya da `sabit_yedek`. Hafta 7'den beri `duzenleme_onerilir` sütunu da var. |
| `test-tablo --bolumler ... [--adet 5] [--saglayici zincir/groq/ollama/mock]` | Test sorularını üretir ve `testler.csv` dosyasına yazar. Otomatik doğrulama sonucunu ve soruyu hangi sağlayıcının ürettiğini de gösterir. Groq anahtarı `GROQ_API_KEY` ortam değişkeninden okunur. |
| `puanla --kartlar ... --testler ... --rouge ... [--cikti ozet.md]` | Etiketlenmiş tablolardan yüzdeleri hesaplar ve rapora konacak Markdown tabloyu yazar. |
| `icerik-kaybi`, `kalip-adaylari` | Hafta 7 ile eklendi, bkz. [`../hafta7/README.md`](../hafta7/README.md). |
| `rouge ... --surum 8`, `kart-tablo ... --surum 8` | Hafta 8 iyileştirmeleriyle ölçer; bkz. [`../hafta8/README.md`](../hafta8/README.md). |

### Ölçüm adımları

1. **Belgeleri toplayın.** Ekipten 5 ile 10 arası gerçek ders notu (PDF veya DOCX).
2. **Referans özetleri yazın.** Her belge için kısa, orta ve detaylı özeti bir kişi elle yazar. `ornek-veri/referanslar.ornek.json` biçimini kullanın, sonra `rouge` komutunu çalıştırın.
3. **Kartları etiketleyin.** `kart-tablo` ile kartları üretin. CSV'yi Excel'de açın ve `dogru` sütununu doldurun: kart doğru ve işe yarar ise **E**, değilse **H**. Mümkünse iki kişi ayrı ayrı etiketlesin.
4. **Soruları etiketleyin.** `test-tablo` ile soruları üretin. `dogru_mu` (doğru cevap gerçekten doğru mu?) ve `metne_dayali_mi` (soru metinden mi?) sütunlarını E/H ile doldurun.
5. **Puanlayın.** `puanla` komutunu çalıştırın. Çıkan `ozet.md` tablosu Hafta 6 raporuna girer.

> **Önemli:** Rapordaki yüzdeler yalnızca ekibin kendi referans özetlerinden ve kendi etiketlerinden gelmelidir. Araç etiket yoksa "-" yazar, sayı uydurmaz. `ornek-veri` klasöründeki dosya sadece biçim örneğidir, gerçek bir ölçüm değildir.

### Örnek belgelerle ilk çalıştırma

Hafta 3'teki `ornek_ders_notu.docx` ile `kart-tablo` çalıştırıldığında 6 bölümden 80 kart çıktı. Bunların yalnızca 36'sının tanımı gerçek bir tanım kalıbından geldi; 44'ü "terimin geçtiği en uzun cümle" yedeğinden geldi. Ayrıca "özelliklerini inceleyelim" ve "çalışırken" gibi terim olmayan ifadeler de kart oldu. Bu, etiketlemede kart doğruluğunun düşük çıkabileceğini gösteriyor. Anahtar terim çıkarıcıya (`KeyTermExtractor`) bir filtre eklemek iyi bir sonraki adım olur.
