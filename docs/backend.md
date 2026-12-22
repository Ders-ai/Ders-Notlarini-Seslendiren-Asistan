# Backend — ayrıntılı kurulum, yapılandırma ve API

> Ana sayfa: [README](../README.md). Bu belge eski README'deki tüm backend ayrıntılarını içerir.

C# / .NET 9 Web API, N-Tier (katmanlı) mimari, PostgreSQL 16, Redis, SignalR.

Tasarım belgeleri (gereksinim analizi, mimari ve ER diyagramları) ve final teknik raporu [`docs/`](README.md)
klasöründedir: [Final raporu](05-final-raporu.md).

## Katmanlar

| Proje | Sorumluluk |
|---|---|
| `SesliAsistan.Entities` | Varlık (entity) sınıfları ve enum'lar (23 tablo) — hiçbir katmana bağımlı değil |
| `SesliAsistan.DataAccess` | EF Core `AppDbContext`, Fluent API konfigürasyonları, repository'ler, Unit of Work |
| `SesliAsistan.Business` | İş kuralları, DTO'lar, doğrulama (FluentValidation), JWT/BCrypt, metin çıkarma (PdfPig, OpenXML), NLP (TextRank, KeyTermExtractor), TTS ve GenAI |
| `SesliAsistan.API` | Controller'lar (77 uç nokta), SignalR hub (`/hubs/notifications`), arka plan işleyicileri (belge işleme, test üretimi, ses parçaları, telefon bildirimleri, günlük tekrar hatırlatması), kimlik doğrulama, RBAC, kullanıcı/IP bazlı istek sınırı, yanıt sıkıştırma, Swagger |
| `SesliAsistan.Tests` | xUnit birim testleri (239 senaryo) |

Bağımlılık yönü: `API → Business → DataAccess → Entities`

### Yapay zekâ modülleri

`yapay-zeka-modulu/hafta6..hafta9` altındaki modüller (Yunus Dik) API'ye bağlıdır
(`src/SesliAsistan.API/YapayZeka/YapayZekaModulKaydi.cs`, `AddYapayZekaModulleri`):

| Modül | Uygulamaya etkisi |
|---|---|
| Hafta 6 | Seslendirme Azure → Piper, test soruları Groq → Ollama → kural tabanlı yedek zinciriyle üretilir |
| Hafta 7 | Azure karakter ve Groq istek kotaları sayılır; kota dolmadan yedeğe geçilir |
| Hafta 8 | Anahtar terim filtresi ve geniş tanım kalıpları (daha doğru bilgi kartları) |
| Hafta 9 | Bilgi kartları kaynak kısıtlı GenAI istemiyle üretilir (arka yüzde kaynak alıntısı); kısa özet paragraf başı/sonu ağırlıklıdır |

Modüller Business'a başvurduğu için Business onları doğrudan çağırmaz: `IFlashcardContentGenerator` ve
`ITitleAwareSummarizer` arayüzleri API'deki adaptörlerle modüllere bağlanır. Groq kullanılamazsa kartlar
kural tabanlı üretilir. Azure anahtarı yoksa seslendirme Piper ile yapılır (varsayılan açık, `Piper:Enabled`); Piper
bu makinede kurulu değilse sahte sese düşülür. Ollama yedeği varsayılan olarak kapalıdır (`Ollama:Enabled`).

## Çalıştırma

```bash
docker compose up -d postgres redis        # yalnızca PostgreSQL + Redis
dotnet tool install --global dotnet-ef     # bir kez
dotnet ef database update -p src/SesliAsistan.DataAccess -s src/SesliAsistan.API
dotnet run --project src/SesliAsistan.API  # Swagger: https://localhost:7180/swagger
dotnet test                                # 239 birim testi çalıştırır
```

### Docker ile çalıştırma (API + PostgreSQL + Redis)

```bash
cp .env.example .env                       # JWT_SECRET'ı doldurun (en az 32 karakter)
docker compose up --build                  # API: http://localhost:5180  ·  sağlık: /health
```

- İmaj `Dockerfile` ile iki aşamada derlenir (.NET 9 SDK → ASP.NET 9 çalışma imajı) ve kök olmayan kullanıcıyla çalışır.
- Konteyner `Production` ortamında açılır; `Database__MigrateOnStartup=true` sayesinde boş veritabanında
  tablolar açılışta oluşturulur. Swagger yalnızca `Development`'ta açıktır
  (`ASPNETCORE_ENVIRONMENT=Development docker compose up` ile açılabilir).
- Yüklenen belgeler, sesler, kota ve kart düzeltme kayıtları `storage` biriminde kalıcıdır.
- API, PostgreSQL sağlık kontrolünü geçmeden başlatılmaz.
- Docker imajında Piper ve Türkçe ses modeli (`tr_TR-dfki-medium`) hazırdır: Azure anahtarı olmadan gerçek Türkçe
  ses üretilir. Model ilk derlemede Hugging Face'ten indirilir (yaklaşık 60 MB).
- Azure / Groq / Expo anahtarları `.env` dosyasından okunur; boş bırakılırsa Piper sesi ve kural tabanlı
  kart/test üretimi kullanılır.
- İmaja Speech SDK'nın istediği `libssl3` ve `libasound2` paketleri eklidir (okunan cümle zamanlaması).

Migration'lar depoda hazırdır; yeni migration oluşturmaya gerek yoktur. Geliştirme ortamında (`Development`)
API açılırken bekleyen migration'lar otomatik uygulanır (diğer ortamlarda `Database:MigrateOnStartup=true` ile),
`dotnet ef database update` adımı isteğe bağlıdır.

Redis kullanmak için `appsettings.json` → `ConnectionStrings:Redis` alanına `localhost:6379` yazın;
boş bırakılırsa bellek içi önbellek kullanılır.

Test soruları ve bilgi kartları Groq API ile üretilir. `Groq:ApiKey` boş bırakılırsa metinden kural tabanlı
sorular ve kartlar üretilir; geliştirmede anahtar `dotnet user-secrets set "Groq:ApiKey" "..."` ile verilir.
Model `openai/gpt-oss-120b`'dir: Groq, önceki `llama-3.3-70b-versatile` modelini 16 Ağustos 2026'da kapattı.

Telefon bildirimleri Expo'nun ücretsiz push servisiyle gönderilir (`ExpoPush` bölümü). Expo hesabında
"push security" açıksa erişim anahtarı `dotnet user-secrets set "ExpoPush:AccessToken" "..."` ile verilir;
`ExpoPush:Enabled=false` gönderimi kapatır.

Yük testi (k6, 100 eşzamanlı kullanıcı): `k6 run -e BASE_URL=http://localhost:5180 tests/load/k6-yuk-testi.js`

### Yapılandırma ve ortam değişkenleri

Gizli değerler dosyaya yazılmaz; geliştirmede `dotnet user-secrets set "<anahtar>" "<değer>"`, sunucuda ortam
değişkeni (`:` yerine `__`, ör. `Groq__ApiKey`) ile verilir.

| Anahtar | Gerekli | Açıklama |
|---|---|---|
| `ConnectionStrings:Postgres` | Evet | PostgreSQL bağlantısı |
| `ConnectionStrings:Redis` | Hayır | Boşsa bellek içi önbellek |
| `Jwt:Secret` | Evet | En az 32 karakter; ses bağlantılarının imzası da bundan türetilir |
| `Tts:AzureApiKey`, `Tts:AzureRegion` | Hayır | Boşsa Piper; Piper da yoksa sahte ses (geliştirme) |
| `Groq:ApiKey` | Hayır | Boşsa test soruları ve kartlar kural tabanlı üretilir; model `Groq:Model` |
| `ExpoPush:AccessToken` | Hayır | Expo "push security" açıksa |
| `ReviewReminder:Enabled`, `ReviewReminder:HourUtc` | Hayır | Günlük tekrar hatırlatması (varsayılan açık, 16 UTC) |
| `Piper:Enabled`, `Piper:ModelPath` | Hayır | Yerel Türkçe seslendirme (varsayılan açık; model `models/tr_TR-dfki-medium.onnx`) |
| `Ollama:Enabled` | Hayır | Yerel soru üretme yedeği (varsayılan kapalı) |
| `Kota:*` | Hayır | Azure karakter ve Groq istek kotası sınırları |

Speech SDK (cümle zamanlaması) Linux sunucuda `libssl3` ve `libasound2` paketlerini ister; yoksa zamanlama ses
süresinden tahmin edilir.

Üretim ortamında `Jwt:Secret` değeri **asla** dosyaya yazılmamalı; ortam değişkeni
(`Jwt__Secret`) veya `dotnet user-secrets` ile verilmelidir.

## İstemci için notlar

- **Ses dosyaları:** Seslendirme uç noktalarının döndürdüğü `url` alanı 6 saat geçerli, imzalı bir bağlantıdır
  (`/api/v1/audio/{id}?expires=...&sig=...`). Oynatıcı bu bağlantıyı Authorization başlığı olmadan doğrudan açabilir;
  imzası geçersiz veya süresi dolmuş bağlantı 404 döner. Her dinlemede bağlantı yeniden alınmalıdır.
- **Test üretimi:** `POST /api/v1/documents/{id}/quizzes` hemen `Pending` durumunda döner (202). Sorular arka planda
  üretilir; istemci `GET /api/v1/quizzes/{id}` ile durumu `Ready` veya `Failed` olana kadar izler.
- **Anlık bildirim:** SignalR bağlantısı `/hubs/notifications?access_token=<JWT>` adresine kurulur ve
  `notification` olayı dinlenir (`{ id, title, message, isRead, createdAt }`). Bağlantı yokken gelen bildirimler
  `GET /api/v1/notifications` ile alınır.
- **Paylaşılan içerik:** Arkadaşlara, gruba veya herkese açık paylaşılan deste, test ve özetler, erişim izni olan
  kullanıcılar tarafından aynı uç noktalarla (`/flashcard-decks/{id}`, `/quizzes/{id}`, `/summaries/{id}`) açılabilir.
- **Telefon bildirimleri:** Uygulama bildirim izni aldıktan sonra Expo anahtarını `POST /api/v1/devices`
  (`{ token, platform: "android" | "ios" }`) ile kaydeder. Çıkışta `POST /api/v1/auth/logout` gövdesine
  `deviceToken` eklenirse sunucu o cihazın kaydını kendisi siler (ayrıca `DELETE /api/v1/devices/{id}` de kullanılabilir).
  Kullanıcı SignalR'a bağlıyken telefon bildirimi gönderilmez. Bildirimin `data` alanında `type`, `targetId` ve
  `notificationId` bulunur (ör. `QuizReady` + test kimliği → test ekranı açılır). Türler
  `GET/PUT /api/v1/users/me/notification-settings` ile ayrı ayrı kapatılabilir.
- **Parçalı ses:** Uzun bölümlerde `GET .../sections/{sid}/audio/parts` ilk parçayı hemen hazırlar; `isComplete`
  true olana kadar tekrar sorgulanarak hazır olan parçalar sıraya eklenir.
- **Düşük güvenli kartlar:** Tanımı kalıpla bulunamayan kartlarda `needsReview: true` gelir ("Düzenlemeniz önerilir");
  kart düzenlenince false olur. Değişen kartların eski ve yeni hâli `flashcard_corrections` tablosunda saklanır.
- **Aralıklı tekrar (Leitner):** "Bugün tekrar et" listesi `GET /api/v1/reviews/due?deckId=&limit=20` ile alınır
  (önce gecikmiş kartlar, sonra yeni kartlar). Her cevap `POST /api/v1/reviews/{cardId}` gövdesinde
  `{ "correct": true }` ("Biliyorum") ya da `false` ("Tekrar et") ile gönderilir; yanıtta yeni kutu ve sonraki tekrar
  zamanı döner. Kutular 1–5, aralıklar 1/2/4/8/16 gündür. Deste ekranındaki ilerleme çubuğu için
  `GET /api/v1/decks/{id}/review-stats` (`boxCounts`, `newCards`, `dueNow`, `masteredPercent`).
- **Tekrar hatırlatması:** Her gün `ReviewReminder:HourUtc` saatinde (varsayılan 16:00 UTC = 19:00 TR) tekrar zamanı
  gelmiş kartı olan kullanıcılara `ReviewReminder` türünde bildirim gider (ayarlardan kapatılabilir).
- **Çevrimdışı dinleme:** `GET .../sections/{sid}/audio/download?voice=` indirme paketini döner: her parça için imzalı
  `url`, `sizeBytes`, `sha256`, `durationMs` ve cümle zamanlaması (`timing`). Parçalar henüz üretiliyorsa `202` döner
  (`Retry-After: 3`, gövdede `readyParts/totalParts`); istemci birkaç saniye sonra tekrar ister.
- **Okunan cümleyi vurgulama:** Parça zamanlaması `GET .../audio/parts/{index}/timing?voice=` ile de alınabilir
  (`sentences[{ index, text, startMs, endMs }]`, `estimated`).
- **Akıştaki öğe sayısı:** `GET /api/v1/feed` öğelerindeki `itemCount`, destede kart, testte soru sayısıdır (özetlerde 0).
- **İstek sınırı:** Giriş yapmış kullanıcı başına dakikada 300, giriş yapmamış istemcide IP başına 120 istek;
  giriş/kayıt uçlarında IP başına dakikada 10. Aşıldığında `429` döner.
- **Moderasyon kararı:** `PUT /api/v1/admin/reports/{id}` gövdesindeki `decision` değeri `1` (incelemeye al),
  `3` (içeriği kaldır) veya `4` (şikâyeti reddet) olabilir.

## Hazır Uç Noktalar (v1 - 77 Endpoint)

### 1. Kimlik Doğrulama ve Profil (FG-1)
- `POST /api/v1/auth/register` — Yeni kullanıcı kaydı
- `POST /api/v1/auth/login` — Giriş (JWT + refresh token rotasyonu)
- `POST /api/v1/auth/refresh` — Token yenileme
- `POST /api/v1/auth/logout` — Çıkış (token iptali; `deviceToken` gönderilirse o telefonun bildirim kaydı da silinir)
- `POST /api/v1/auth/forgot-password` — Şifre sıfırlama kodu gönderme
- `POST /api/v1/auth/reset-password` — Kod ile şifre sıfırlama
- `GET/PUT/DELETE /api/v1/users/me` — Profil görüntüle / güncelle / hesabı sil (KVKK)
- `PUT /api/v1/users/me/password` — Şifre değiştir (oturumları kapat)
- `GET/PUT /api/v1/users/me/notification-settings` — Telefon bildirimi tercihleri (tür bazında)
- `GET /api/v1/users/me/shares` — "Paylaşımlarım": kullanıcının kendi paylaşımları
- `GET /api/v1/users/me/stats` — Profil sayaçları (paylaşım, arkadaş, grup)

### 2. Belge Yükleme ve Konu Ağacı (FG-2, FG-5)
- `POST /api/v1/documents` — PDF/.docx yükleme (≤ 20 MB, 202 Accepted)
- `GET /api/v1/documents` — Sayfalı listeleme ve başlığa göre arama
- `GET /api/v1/documents/{id}` — Belge ayrıntısı, işleme durumu ve konu ağacı
- `GET /api/v1/documents/{id}/sections/{sid}` — Bölüm metni
- `POST /api/v1/documents/{id}/reprocess` — Belgeyi yeniden işleme
- `DELETE /api/v1/documents/{id}` — Belge ve dosyasını silme

### 3. Seslendirme (TTS) ve Dinleme Konumu (FG-3)
- `GET /api/v1/documents/{id}/sections/{sid}/audio` — Bölüm seslendirmesi (önbellek destekli)
- `GET /api/v1/documents/{id}/sections/{sid}/audio/parts` — Parçalı ses: ilk parça hemen, kalanlar arka planda
- `GET /api/v1/audio/{audioId}?expires=&sig=` — Ses dosyasını imzalı bağlantıyla akış (stream) olarak çalma (Range header)
- `GET /api/v1/documents/{id}/sections/{sid}/audio/download?voice=` — Çevrimdışı dinleme paketi (SHA-256 doğrulamalı, FG-9)
- `GET /api/v1/documents/{id}/sections/{sid}/audio/parts/{index}/timing?voice=` — Okunan cümle vurgulaması için zamanlama (FG-9)
- `GET /api/v1/audio/files?key=&expires=&sig=` — İndirme paketindeki ses parçasını imzalı bağlantıyla iletme
- `GET /api/v1/tts/voices` — Kullanılabilir Türkçe sesler
- `PUT /api/v1/documents/{id}/progress` — Dinleme konumunu kaydetme
- `GET /api/v1/documents/{id}/progress` — Kaldığı yerden devam bilgisi

### 4. Sesli Özet (FG-4)
- `POST /api/v1/documents/{id}/sections/{sid}/summary` — TextRank tabanlı özet üretme (kısa/orta/detaylı)
- `GET /api/v1/summaries/{id}` — Özet metni
- `GET /api/v1/summaries/{id}/audio` — Özet seslendirmesi

### 5. Bilgi Kartları (FG-6)
- `POST /api/v1/documents/{id}/sections/{sid}/flashcards` — Bölümden kilit kavram çıkarımı (TF-IDF + F5) ve bilgi kartı destesi üretme
- `GET /api/v1/flashcard-decks` — Desteleri listeleme
- `GET /api/v1/flashcard-decks/{deckId}` — Deste ve kartlarını görüntüleme
- `PUT /api/v1/flashcards/{cardId}` — Kartı düzenleme
- `POST /api/v1/flashcard-decks/{deckId}/cards` — Desteye elle kart ekleme (`{ front, back }`, 201)
- `DELETE /api/v1/flashcards/{cardId}` — Kartı silme
- `DELETE /api/v1/flashcard-decks/{deckId}` — Desteyi silme
- `GET /api/v1/flashcards/{cardId}/audio` — Kartın sesli hâli (ön / arka)
- `GET /api/v1/reviews/due?deckId=&limit=20` — Aralıklı tekrar: tekrar zamanı gelmiş kartlar (önce gecikmiş, sonra yeni)
- `POST /api/v1/reviews/{cardId}` — Karta verilen cevabı kaydetme; yeni kutu ve sonraki tekrar zamanı
- `GET /api/v1/decks/{id}/review-stats` — Kutu dağılımı, bugün tekrar edilecek kart sayısı, öğrenilen oran

### 6. GenAI ile Çoktan Seçmeli Testler (FG-6)
- `POST /api/v1/documents/{id}/quizzes` — Groq API ile test üretme isteği (202 Accepted)
- `GET /api/v1/quizzes/{quizId}` — Test durumu ve soruları (doğru cevap gizli)
- `POST /api/v1/quizzes/{quizId}/attempts` — Cevapları gönderme ve sunucu puanlaması
- `GET /api/v1/quizzes/{quizId}/attempts` — Başarı geçmişi
- `GET /api/v1/quizzes` — "Testlerim": kullanıcının testleri, son puan ve deneme sayısıyla
- `GET /api/v1/quizzes/quota` — Günlük test üretim kotası (`used`, `limit`, `remaining`; sınır `Groq:MaxDailyQuizzesPerUser`)

### 7. İşbirlikçi Ağ ve Sosyal Paylaşım (FG-7)
- `GET /api/v1/users/search?q=` — Kullanıcı arama (e-posta gizli)
- `POST /api/v1/friends/requests` — Arkadaşlık isteği gönderme
- `PUT /api/v1/friends/requests/{id}` — İsteği kabul etme / reddetme
- `GET /api/v1/friends` — Arkadaş listesi ve bekleyen istekler
- `DELETE /api/v1/friends/{userId}` — Arkadaşlıktan çıkarma / engelleme
- `POST /api/v1/shares` — İçeriği gizlilik düzeyiyle (Private/Friends/Group/Public) paylaşma
- `PUT /api/v1/shares/{id}` — Gizlilik düzeyini güncelleme
- `DELETE /api/v1/shares/{id}` — Paylaşımı geri alma (içeriğin kendisi silinmez)
- `GET /api/v1/feed?cursor=` — İmleç tabanlı sosyal akış
- `POST /api/v1/shares/{id}/copy` — "Kütüphaneme ekle" ile bağımsız kopyalama
- `POST /api/v1/groups` — Çalışma grubu oluşturma (8 karakterlik davet kodu)
- `POST /api/v1/groups/join` — Davet koduyla gruba katılma (maks 30 üye)
- `GET /api/v1/groups/{id}` — Grup bilgisi ve üyeleri
- `POST /api/v1/groups/{id}/invite-code` — Davet kodunu yenileme (yalnızca grup sahibi)
- `DELETE /api/v1/groups/{id}` — Grubu silme (yalnızca grup sahibi; grup paylaşımları "Özel" olur)
- `DELETE /api/v1/groups/{id}/members/{memberId}` — Üyeyi çıkarma / gruptan ayrılma
- `GET /api/v1/notifications` — Bildirimleri listeleme
- `PUT /api/v1/notifications/read` — Bildirimleri okundu işaretleme
- `WS /hubs/notifications` — SignalR anlık bildirim iletimi
- `POST /api/v1/devices` — Telefon bildirimi için cihaz kaydı (Expo push anahtarı)
- `DELETE /api/v1/devices/{id}` — Cihaz kaydını silme (çıkışta)

### 8. Yönetim Paneli ve Moderasyon (FG-8)
- `POST /api/v1/reports` — İçerik şikâyet etme (yalnızca görülebilen içerik; günlük 5 sınır; 3 şikâyette otomatik UnderReview)
- `GET /api/v1/admin/reports` — Şikâyet kuyruğu (yalnızca Admin)
- `PUT /api/v1/admin/reports/{id}` — Moderasyon kararı (İncelemeye al / Kaldır / Reddet; şikâyet edene ve içerik sahibine bildirim)
- `PUT /api/v1/admin/users/{id}/status` — Kullanıcıyı askıya alma / açma (oturumlar iptal, askı süresince giriş yapılamaz)
- `GET /api/v1/admin/stats` — Genel sistem ve yapay zeka kullanım istatistikleri
- `GET /api/v1/admin/users?search=&page=&pageSize=` — Kullanıcı listesi (belge, paylaşım, kaldırılan içerik ve gelen şikâyet sayılarıyla)
- `GET /api/v1/admin/users/{id}` — Kullanıcı ayrıntısı
- `GET /api/v1/admin/audit?limit=50` — Denetim kaydı (yönetici işlemleri, en yeni önce)
