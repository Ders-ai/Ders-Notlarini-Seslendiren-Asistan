# 3. Sistem Mimarisi (Hafta 3)

Backend, her katmanın yalnızca bir alt katmanı tanıdığı dört katmanlı (N-Tier) bir .NET 9 çözümüdür.
Bu yapı iş kurallarının arayüzden ve veritabanından bağımsız test edilebilmesini, dış sağlayıcıların (TTS, GenAI)
arayüzler aracılığıyla değiştirilebilmesini ve ekip üyelerinin farklı katmanlarda birbirini engellemeden
çalışabilmesini sağlar. Katmanlar arası bağımlılıklar .NET'in yerleşik bağımlılık enjeksiyonu ile yönetilir.

## N-Tier Mimari Diyagramı

```mermaid
flowchart TB
    mobile["Mobil istemci<br/>React Native (Expo)"]

    subgraph API["SesliAsistan.API · Sunum katmanı"]
        direction LR
        ctrl["Controller'lar<br/>/api/v1/*"]
        hub["SignalR hub<br/>/hubs/notifications"]
        mw["Ara katmanlar<br/>JWT · RBAC · Rate Limiter<br/>ProblemDetails hata yönetimi"]
        jobs["Arka plan işleyicileri<br/>belge işleme · test üretimi"]
    end

    subgraph BUS["SesliAsistan.Business · İş katmanı"]
        direction LR
        svc["Servisler<br/>Auth · Document · Tts · Summary<br/>Flashcard · Quiz · Share · Moderation"]
        nlp["Metin ve NLP<br/>PdfPig · OpenXML · TextRank<br/>KeyTermExtractor · TextChunker"]
        val["Doğrulama ve güvenlik<br/>FluentValidation · BCrypt · JWT"]
        ports["Sağlayıcı arayüzleri<br/>ITtsProvider · IQuizGenerator<br/>IFileStorage · IEmailSender"]
    end

    subgraph DAL["SesliAsistan.DataAccess · Veri erişim katmanı"]
        direction LR
        ctx["AppDbContext<br/>Fluent API konfigürasyonları"]
        repo["Repository'ler<br/>Unit of Work"]
        mig["Migration'lar"]
    end

    subgraph ENT["SesliAsistan.Entities · Varlık katmanı"]
        poco["Varlık sınıfları (POCO) ve enum'lar"]
    end

    pg[("PostgreSQL 16")]
    redis[("Redis")]
    files[("Dosya deposu<br/>belgeler ve sesler")]
    azure["Azure AI Speech (F0)<br/>yedek: Piper"]
    groq["Groq API<br/>yedek: Ollama"]

    mobile -- "HTTPS + JWT" --> ctrl
    mobile -- "WebSocket" --> hub
    API --> BUS --> DAL --> ENT
    ctx --> pg
    svc --> redis
    svc --> files
    ports --> azure
    ports --> groq
```

## Katman Sorumlulukları

| Katman / proje | Sorumluluk | Teknoloji |
|---|---|---|
| Sunum (`SesliAsistan.API`) | HTTP uç noktaları, kimlik doğrulama ve yetkilendirme, hata yönetimi, API dokümantasyonu, SignalR, arka plan işleyicileri | ASP.NET Core 9, JWT Bearer, Swagger, Rate Limiter, SignalR |
| İş (`SesliAsistan.Business`) | İş kuralları, doğrulama, DTO dönüşümleri, şifreleme, metin çıkarma, konu ağacı, özet, kart ve test üretimi, dış servis soyutlamaları | FluentValidation, BCrypt, PdfPig, OpenXML SDK |
| Veri erişim (`SesliAsistan.DataAccess`) | Veritabanı bağlamı, tablo konfigürasyonları, repository ve Unit of Work desenleri, migration'lar | EF Core 9, Npgsql |
| Varlık (`SesliAsistan.Entities`) | Tablolara karşılık gelen sınıflar ve enum tipleri; hiçbir katmana bağımlı değildir | Saf C# sınıfları |
| Test (`SesliAsistan.Tests`) | İş katmanının birim testleri; veritabanı sunucusu gerektirmez | xUnit, FluentAssertions, EF Core InMemory |

Bağımlılık yönü tek yönlüdür: `API → Business → DataAccess → Entities`.

## Temel Akışlar

### Belge yükleme ve asenkron işleme (FG-2, FG-5)

İstek sırasında yalnızca dosya doğrulanıp kaydedilir ve istemciye hemen `202 Accepted` döner; metin çıkarma ve
konu ağacı oluşturma arka planda yapılır. Böylece büyük belgeler HTTP isteğini bekletmez.

```mermaid
sequenceDiagram
    participant M as Mobil istemci
    participant C as DocumentsController
    participant S as DocumentService
    participant Q as İşleme kuyruğu
    participant W as DocumentProcessingWorker
    participant DB as PostgreSQL

    M->>C: POST /api/v1/documents (PDF/.docx)
    C->>S: UploadAsync
    S->>S: Uzantı + magic bytes + 20 MB kontrolü
    S->>DB: documents (Status = Uploaded)
    S->>Q: Belge kimliği kuyruğa
    C-->>M: 202 Accepted
    W->>Q: Kuyruktan al
    W->>DB: Status = Processing
    W->>W: Metin çıkarma (PdfPig / OpenXML) ve başlık tespiti
    W->>DB: document_sections (konu ağacı), Status = Ready / Failed
    M->>C: GET /api/v1/documents/{id} (durum izleme)
```

### Seslendirme ve ses önbelleği (FG-3)

Aynı metin aynı ses ve hızla daha önce üretildiyse dış servis çağrılmaz. Metin cümle sınırlarından ≤ 3.000 karakterlik
parçalara bölünür, parçalar en fazla 3 eşzamanlı istekle sentezlenip sırayla birleştirilir. İstemciye dönen ses
bağlantısı 6 saat geçerli ve HMAC ile imzalıdır.

```mermaid
flowchart LR
    req["GET .../sections/{sid}/audio"] --> hash["Metin SHA-256 + ses + hız"]
    hash --> hit{"audio_assets'te var mı?"}
    hit -- Evet --> url["İmzalı bağlantı döner<br/>fromCache = true"]
    hit -- Hayır --> chunk["TextChunker ile parçala"]
    chunk --> ssml["SsmlBuilder ile SSML"]
    ssml --> tts["ITtsProvider<br/>(en fazla 3 paralel, 429'da yeniden dene)"]
    tts --> save["Dosyayı kaydet, audio_assets'e yaz"]
    save --> url
```

### Test üretimi (FG-6)

Test kaydı `Pending` durumunda oluşturulup istemciye hemen `202` döner. Sorular arka planda Groq ile üretilir,
JSON şeması ve metne dayanak kontrolünden geçen sorular kaydedilir. Puanlama sunucuda yapılır; doğru cevap istemciye
gönderilmez.

### Paylaşım ve erişim kontrolü (FG-7)

Rol tabanlı yetkilendirme (RBAC), her içerik için ayrıca yapılan kaynak tabanlı kontrolle tamamlanır.
`ShareAccessHandler` içeriğin sahibine ve yöneticilere her zaman, diğer kullanıcılara ise gizlilik düzeyine göre
(Herkese açık / Arkadaşlar / Grup) erişim verir. Yetkisiz istekte içeriğin varlığını da gizlemek için `404` döner.

## Güvenlik Tasarımı

| Tehdit | Önlem |
|---|---|
| Parola ele geçirilmesi | BCrypt (iş faktörü 12); yenileme anahtarları ve sıfırlama kodları SHA-256 özetiyle saklanır |
| Çalınan yenileme anahtarı | Her kullanımda rotasyon; eski anahtar tekrar kullanılamaz |
| Kaba kuvvet / kullanıcı tespiti | Giriş ve kayıtta istek sınırı; hatalı girişte tek tip mesaj; sıfırlama kodunda 5 deneme sınırı |
| Yetkisiz erişim (IDOR) | UUID anahtarlar, sahiplik ve paylaşım kontrolü, başkasının kaydına `404` |
| Zararlı dosya yükleme | Uzantı + dosya imzası (magic bytes) kontrolü, sunucu tarafında üretilen dosya yolları |
| Ses dosyasına yetkisiz erişim | Süreli ve imzalı ses bağlantısı |
| Askıya alınan kullanıcı | Askı süresince giriş ve oturum yenileme engellenir, oturumları iptal edilir |

## Hata Yönetimi

Tüm hatalar merkezi bir ara katman (`ExceptionHandlingMiddleware`) tarafından RFC 7807 `ProblemDetails` biçiminde
döndürülür. İş katmanındaki özel istisnalar HTTP durum kodlarına eşlenir:

| İstisna | HTTP |
|---|---|
| `BusinessValidationException` | 400 |
| `UnauthorizedAppException` | 401 |
| `ForbiddenAppException` | 403 |
| `NotFoundException` | 404 |
| `ConflictException` | 409 |
