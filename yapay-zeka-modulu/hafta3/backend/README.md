# Ders Notlarını Seslendiren Öğrenme Asistanı · Backend (Adım 1)

Bu klasör projenin **ilk modülüdür**: veritabanı şeması + .NET 9 N-Tier Web API iskeleti.
Derlenmiş, PostgreSQL ve Redis'e karşı uçtan uca denenmiş durumdadır.

Mimari şemalar ve ER diyagramı: [docs/mimari.md](docs/mimari.md)

---

## 1. Neden bu modülle başlıyoruz?

| Gerekçe | Açıklama |
|---|---|
| Herkesin bağımlı olduğu sözleşme | Mobil uygulama (Dilara) ve AI servisi (Yunus) backend'in uç noktalarına ve veri modeline göre kodlanır. Bu sözleşme ilk gün sabitlenirse üç kişi paralel çalışabilir. |
| MVP'nin "Mutlaka" gereksinimlerinin ortak tabanı | Hesap Yönetimi, Belge Yükleme, Konu Ağacı, TTS, Sesli Özet, Kart/Test modüllerinin hepsi aynı `User` ve `Document` tablolarına bağlıdır. |
| Geri dönüşü en pahalı karar | Tablo ve ilişkiler sonradan değişirse migration, API ve istemci aynı anda bozulur. Şema erken ve bilinçli kurulmalı. |
| Güvenlik baştan gelmeli | JWT + RBAC (Öğrenci / Yönetici) ve KVKK gereği "her kullanıcı yalnızca kendi belgesini görür" kuralı sonradan eklenince sızıntı riski doğar. |

**Önerilen sıralama (MVP):**

1. **Veritabanı + N-Tier iskelet + Kimlik doğrulama** ← bu klasör
2. Belge yükleme + AI servisiyle sözleşme (metin çıkarma, konu ağacı) ← iskeleti hazır
3. TTS (tam metin / bölüm seslendirme) ve ses dosyası sunumu
4. Sesli özet
5. Bilgi kartları ve GenAI test üretimi
6. İşbirlikçi ağ (arkadaşlık, paylaşım) ve yönetim paneli (MoSCoW: S)

### Bu sprintte ekip nasıl paralel çalışır?

| Kişi | Bu sprint |
|---|---|
| **Abdulkerim** (Backend) | Bu iskeleti repoya alır, refresh token, profil güncelleme ve şifre sıfırlama uçlarını ekler; birim testleri yazar. |
| **Dilara** (Frontend) | Wireframe'leri bitirir; React Native (Expo) projesini açar; giriş/kayıt ve belge listesi ekranlarını Swagger'daki uçlara bağlar (`/api/auth/*`, `/api/documents`). |
| **Yunus** (AI) | Python (FastAPI) servisini açar; `POST /process` isteğini alıp PDF/DOCX'ten başlık hiyerarşisini çıkarır ve sonucu backend'in geri çağrı ucuna gönderir (sözleşme aşağıda). |

---

## 2. Klasör yapısı

```
backend-baslangic/
├── DersAsistani.sln
├── Directory.Build.props          # net9.0, nullable, implicit usings (tüm projeler)
├── Directory.Packages.props       # NuGet sürümleri tek yerde
├── docker-compose.yml             # PostgreSQL 17 + Redis 7
├── .config/dotnet-tools.json      # dotnet-ef aracı
├── docs/mimari.md                 # Katman şeması, akışlar, ER diyagramı
└── src/
    ├── DersAsistani.Core/         # Katmanlardan bağımsız ortak yapı taşları
    │   ├── Entities/BaseEntity.cs         (Id, CreatedAt, UpdatedAt)
    │   ├── DataAccess/                    (IRepository<T>, EfRepositoryBase, IUnitOfWork)
    │   └── Results/ServiceResult.cs       (Business → API standart sonuç tipi)
    │
    ├── DersAsistani.Entities/     # Veritabanı varlıkları + DTO'lar
    │   ├── Identity/      User, Role, UserRole, RoleNames
    │   ├── Documents/     Document, DocumentSection (konu ağacı), AudioTrack, Summary
    │   ├── Learning/      FlashcardDeck, Flashcard, Quiz, QuizQuestion, QuizOption, QuizAttempt
    │   ├── Social/        Friendship
    │   ├── Enums/         DocumentStatus, Visibility, AudioKind ...
    │   └── Dtos/          Auth ve Document istek/yanıt modelleri
    │
    ├── DersAsistani.DataAccess/   # EF Core + PostgreSQL
    │   ├── Context/AppDbContext.cs
    │   ├── Configurations/        (Fluent API: tablo adları, indeksler, ilişkiler, rol seed'i)
    │   ├── Repositories/          (Abstract: arayüzler, Concrete: EF uygulamaları)
    │   └── Migrations/            (InitialCreate)
    │
    ├── DersAsistani.Business/     # İş kuralları
    │   ├── Abstract/              (IAuthService, IUserService, IDocumentService, IFileStorage, IAiProcessingClient)
    │   ├── Concrete/              (AuthService, UserService, DocumentService, JwtTokenService)
    │   ├── Integrations/          (LocalFileStorage, HttpAiProcessingClient → isteğe bağlı Python servisi)
    │   ├── TextProcessing/        (PdfPig + OpenXML metin çıkarma, başlık tespiti, konu ağacı, arka plan kuyruğu)
    │   └── Options/               (JwtOptions, StorageOptions, AiServiceOptions)
    │
    └── DersAsistani.API/          # Sunum katmanı (REST)
        ├── Controllers/           (Auth, Users, Documents, InternalDocuments)
        ├── Infrastructure/        (JWT + Swagger kurulumu, ApiKey filtresi, hata yakalayıcı, seed)
        ├── Program.cs
        └── appsettings*.json
```

**Bağımlılık yönü tek yönlüdür:** `API → Business → DataAccess → Entities → Core`.
Controller'lar repository'ye doğrudan erişmez; Business katmanı ASP.NET'in `IFormFile` gibi tiplerini bilmez.

---

## 3. Çalıştırma

Gerekenler: .NET 9 SDK, Docker Desktop.

```bash
cd backend-baslangic
docker compose up -d                 # PostgreSQL + Redis
dotnet tool restore                  # dotnet-ef
dotnet run --project src/DersAsistani.API
```

- Swagger: http://localhost:5080/swagger
- Sağlık kontrolü: http://localhost:5080/health
- Development ortamında migration'lar açılışta otomatik uygulanır ve bir yönetici hesabı oluşur:
  `admin@dersasistani.local` / `Admin123!`

Şemayı değiştirdikten sonra yeni migration:

```bash
dotnet ef migrations add <Ad> -p src/DersAsistani.DataAccess -s src/DersAsistani.API -o Migrations
```

> **Gizli anahtarlar:** `appsettings.Development.json` içindeki JWT anahtarı ve AI API anahtarı yalnızca yerel geliştirme içindir.
> Sunucuda `Jwt__SecretKey`, `AiService__CallbackApiKey`, `ConnectionStrings__Postgres` ortam değişkenleriyle verilmelidir.

---

## 4. Hazır olan uç noktalar

| Metot | Yol | Yetki | Açıklama |
|---|---|---|---|
| POST | `/api/auth/register` | Herkes | Öğrenci hesabı açar, token döner |
| POST | `/api/auth/login` | Herkes | Token döner (`accessToken`, `expiresAt`, `user`) |
| GET | `/api/users/me` | Giriş yapmış | Profil |
| GET | `/api/users` | **Admin** | Kullanıcı listesi (RBAC örneği) |
| POST | `/api/documents` | Giriş yapmış | `multipart/form-data`: `file` (.pdf/.docx, ≤ 20 MB), `title` (opsiyonel) |
| GET | `/api/documents` | Giriş yapmış | Kendi belgeleri |
| GET | `/api/documents/{id}` | Sahibi | Belge ayrıntısı ve durumu |
| GET | `/api/documents/{id}/tree` | Sahibi | Konu ağacı (Redis'te önbellekli); belge hazır değilse 409 |
| GET | `/api/documents/{id}/sections/{sectionId}` | Sahibi | Seçilen bölümün metni (seslendirme girdisi); belge hazır değilse 409 |
| POST | `/api/documents/{id}/reprocess` | Sahibi | Belgeyi yeniden işleme kuyruğuna alır (ör. `Failed` olanlar) |
| DELETE | `/api/documents/{id}` | Sahibi | Belgeyi ve dosyasını siler |
| POST | `/api/internal/documents/{id}/processing-result` | `X-Api-Key` | Yalnızca dış AI servisi çağırır (`AiService:BaseUrl` doluysa) |
| POST | `/api/decks` | Giriş yapmış | Bilgi kartı destesi oluşturur (`title`, opsiyonel `documentId`) |
| GET | `/api/decks` | Giriş yapmış | Kendi desteleri ve kart sayıları |
| GET | `/api/decks/{id}` | Sahibi | Deste ve kartları |
| POST | `/api/decks/{id}/cards` | Sahibi | Desteye kart ekler (`front`, `back`) |
| GET | `/api/decks/{id}/review-stats` | Sahibi | Leitner kutu dağılımı, bugün tekrar edilecek kart sayısı, öğrenilen oran |
| GET | `/api/reviews/due?deckId=&limit=20` | Giriş yapmış | Tekrar zamanı gelmiş kartlar (önce gecikmiş, sonra yeni kartlar) |
| POST | `/api/reviews/{cardId}` | Kart sahibi | Cevabı kaydeder (`{"correct": true}`); yeni kutu ve sonraki tekrar zamanı döner |

Hatalar her zaman RFC 7807 `ProblemDetails` biçimindedir (`status`, `title`, `detail`). Enum'lar JSON'da metin gider (`"status": "Ready"`).

### Dilara için (React Native)

- Her istekte `Authorization: Bearer <accessToken>` başlığı.
- Belge durumu `Uploaded → Processing → Ready / Failed` akar; `Ready` olana kadar liste ekranında yükleniyor göstergesi, ardından konu ağacı ekranı.
- Belge `Failed` olursa `processingError` alanında kullanıcıya gösterilecek Türkçe neden gelir (ör. taranmış PDF); "Yeniden dene" butonu `POST /reprocess` çağırır.
- Konu ağacında bir düğüme dokunulunca `GET /sections/{sectionId}` ile o bölümün metni alınır.
- `tree` yanıtı iç içe gelir: `[{ id, title, level, order, children: [...] }]`, doğrudan ağaç/akordeon bileşenine verilebilir.

### Metin çıkarma ve konu ağacı (Yunus Dik, Hafta 3)

Belgeler **backend içinde** işlenir (`Business/TextProcessing/`); ayrı bir servis çalıştırmak gerekmez.

| Adım | Sınıf | Ne yapar |
|---|---|---|
| Kuyruk | `InProcessAiProcessingClient`, `DocumentProcessingQueue` | Yükleme isteği beklemeden döner (`Processing`), belge kimliği kuyruğa girer |
| Arka plan | `DocumentProcessingWorker` | Kuyruktaki belgeyi okur, işler, sonucu kaydeder (`Ready` / `Failed`). Açılışta `Processing`'te kalanları tekrar kuyruğa alır |
| PDF | `PdfTextExtractor` (PdfPig) | Okuma sırasıyla metin; her sayfada tekrar eden üst/alt bilgi ve sayfa numaraları atılır; satır sonu tireleri birleştirilir |
| Word | `DocxTextExtractor` (OpenXML SDK) | Başlıklar stilden: `Heading1`, Türkçe Word'de `Balk1`, `Title`; tanınmazsa anahat düzeyi |
| Başlık | `HeadingDetector` | PDF'te `1.`, `2.3`, `3.1.2)` gibi numaralı satırlar; cümle gibi biten / uzun satırlar başlık sayılmaz |
| Ağaç | `SectionTreeBuilder` | Yığın algoritmasıyla ebeveyn–çocuk; atlanan seviyeler normalize edilir; ilk başlıktan önceki metin "Ön Bilgiler"; başlık yoksa her sayfa bir bölüm |
| Hata | `DocumentTextProcessor` | Taranmış PDF, şifreli veya bozuk dosyada anlaşılır Türkçe mesajla `Failed` |

İsteğe bağlı dış servis: `AiService:BaseUrl` doldurulursa backend içi işleme yerine aşağıdaki sözleşme kullanılır.

1. Belge yüklenince backend, `AiService:BaseUrl` doluysa şu isteği atar:
   ```http
   POST {BaseUrl}/process
   { "documentId": "…", "storagePath": "<userId>/<documentId>.pdf", "callbackUrl": "http://…/api/internal/documents/{id}/processing-result" }
   ```
2. Servis işini bitirince `callbackUrl`'e `X-Api-Key` başlığıyla şunu gönderir:
   ```json
   {
     "success": true,
     "sections": [
       { "title": "1. Giriş", "content": "…", "children": [
           { "title": "1.1 Amaç ve Hedefler", "content": "…", "children": [] } ] },
       { "title": "2. Yöntem", "content": "…" }
     ]
   }
   ```
   Hata durumunda: `{ "success": false, "error": "PDF okunamadı" }` → belge `Failed` olur.

---

## 5. Uçtan uca doğrulama (yapılan testler)

PostgreSQL 16 + Redis 7 üzerinde: kayıt (200), aynı e-posta (409), yanlış şifre (401), `me` (200),
öğrenci ile `/api/users` (403), admin ile (200), token'sız istek (401), .txt yükleme (400),
PDF ve DOCX yükleme (200), işlenmemiş belgenin ağacı (409), başka kullanıcının belgesi (404),
API anahtarsız geri çağrı (401), anahtarlı geri çağrı (204), konu ağacı (200, Redis'e yazıldı), silme (204 → 404).

Metin çıkarma (PostgreSQL 16, Hafta 3): Türkçe .docx (Heading 1–3 stilleri) → `Ready`, 3 seviyeli ağaç ve "Ön Bilgiler";
LibreOffice'ten çıkmış 3 sayfalık Türkçe PDF (numaralı başlıklar, her sayfada üst bilgi + sayfa numarası) → `Ready`,
`1. Giriş › 1.1 Amaç`, `2. Ağaçlar › 2.1.1 İkili Arama Ağacı`, `3. Sonuç`; üst bilgi ve sayfa numaraları metinde yok,
Türkçe karakterler korunuyor; bölüm metni (200), olmayan bölüm (404); görüntü PDF → `Failed` + `processingError`,
ağacı 409 + nedeni; `reprocess` (200 → yeniden işlenir), hazır belgenin yeniden işlenmesi eski ağacı değiştiriyor.

Aralıklı tekrar (PostgreSQL 16): deste oluşturma (200), boş deste adı (400), 3 kart ekleme (sıra 1-2-3), 3 yeni kart
"due" listesinde (200), doğru cevap → 2. kutu / 2 gün, yanlış cevap → 1. kutu / 1 gün, cevaplanan kartlar listeden çıkıyor,
deste özeti `[1,1,0,0,0]`, gecikmiş kartlar yeni kartlardan önce geliyor, başka kullanıcının kartı/destesi (404),
`limit=0` (400), token'sız istek (401), veritabanı `Box` 1-5 kısıtı 6 değerini reddediyor.

### Aralıklı tekrar (Leitner kutu sistemi)

- Kartlar 5 kutuda tutulur; tekrar aralıkları 1, 2, 4, 8, 16 gündür (`Business/Learning/LeitnerScheduler.cs`).
- "Biliyorum" (`correct: true`) kartı bir üst kutuya taşır; "Tekrar et" (`correct: false`) 1. kutuya döndürür ve ertesi gün yeniden sorar.
- İlerleme `flashcard_review_states` tablosunda kullanıcı başına tutulur (migration: `FlashcardReviewStates`).
- `ReviewReminderWorker` her gün `ReviewReminder:HourUtc` saatinde (varsayılan 16 UTC = 19:00 TR) tekrar günü gelmiş kartı olan kullanıcılar için `IReviewReminderSender` çağırır. Varsayılan gönderici loglar; telefon bildirimi servisi bu arayüzü uygulayıp DI'da yerine kaydedilir.

### Testler

```bash
dotnet test
```

`tests/DersAsistani.Tests`: Leitner kuralları, tekrar servisi (yeni/gecikmiş kart sırası, kullanıcıya özel ilerleme, başka kullanıcının kartına erişim engeli, deste özeti, günlük hatırlatma) ve deste servisi için 27 test senaryosu (EF Core InMemory + FakeTimeProvider).

`TextExtractionTests` (12 test, 26 senaryo): numaralı başlık seviyesi, düz metnin başlık sayılmaması, Heading/Balk stil eşlemesi, ebeveyn bağlama, atlanan seviyeler, ilk başlık öncesi metin, başlıksız belge, Word ve PDF'ten uçtan uca ağaç, özel stilde anahat düzeyi, metinsiz (taranmış) PDF, bozuk dosya. `DocumentProcessingTests` (4): yeniden işleme, başkasının belgesi, bölüm metni. Toplam **57** test.

## 6. Sıradaki adımlar

- [ ] Refresh token + şifre sıfırlama + profil güncelleme (Hesap Yönetimi MVP'si)
- [x] xUnit test projesi (birim testleri) · [ ] `WebApplicationFactory<Program>` ile entegrasyon testleri
- [ ] Rate limiting (`/api/auth/*` için) ve HTTPS zorunluluğu (prod)
- [ ] TTS uçları: `AudioTrack` üretimi, ses dosyasının `Range` destekli akışla sunulması
- [x] Bilgi kartı destesi uçları ve Leitner aralıklı tekrar
- [ ] Özet ve test uçları (tablolar hazır)
- [ ] Dosya depolamayı MinIO/S3'e taşıma (`IFileStorage` arayüzü değişmeden)
