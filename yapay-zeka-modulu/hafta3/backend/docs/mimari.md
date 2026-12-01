# Mimari Şema

Diyagramlar Mermaid ile yazıldı; GitHub ve VS Code (Markdown Preview Mermaid eklentisi) doğrudan çizer.

## 1. Sistem bağlamı

```mermaid
flowchart LR
    subgraph Mobil["React Native (Dilara)"]
        RN[Mobil uygulama<br/>iOS / Android]
    end

    subgraph Backend[".NET 9 Web API (Abdulkerim)"]
        API[DersAsistani.API]
    end

    subgraph AI["Python AI servisi (Yunus)"]
        NLP[Metin çıkarma<br/>Konu ağacı · Özet]
        GEN[GenAI<br/>Kart / Test]
        TTS[TTS<br/>Türkçe seslendirme]
    end

    PG[(PostgreSQL)]
    RD[(Redis)]
    FS[(Dosya deposu<br/>PDF · DOCX · MP3)]

    RN -- "HTTPS + JWT" --> API
    API --> PG
    API --> RD
    API --> FS
    API -- "POST /process" --> NLP
    NLP -- "callback + X-Api-Key" --> API
    NLP --- GEN
    NLP --- TTS
    AI --> FS
```

## 2. Katmanlar (N-Tier)

```mermaid
flowchart TB
    API["<b>DersAsistani.API</b><br/>Controllers · JWT/RBAC · Swagger · Hata yakalama"]
    BUS["<b>DersAsistani.Business</b><br/>AuthService · DocumentService · JwtTokenService<br/>IFileStorage · IAiProcessingClient · Redis önbellek"]
    DAL["<b>DersAsistani.DataAccess</b><br/>AppDbContext · Fluent API · Repository'ler · Migrations"]
    ENT["<b>DersAsistani.Entities</b><br/>Varlıklar · Enum'lar · DTO'lar"]
    CORE["<b>DersAsistani.Core</b><br/>BaseEntity · IRepository · IUnitOfWork · ServiceResult"]

    API --> BUS --> DAL --> ENT --> CORE
    DAL --> CORE
```

**Kurallar**

| Katman | Yapar | Yapmaz |
|---|---|---|
| API | HTTP'yi alır, kimliği doğrular, `ServiceResult`'ı HTTP koduna çevirir | İş kuralı içermez, `DbContext` görmez |
| Business | Doğrulama, yetki (belge sahibi mi?), dosya, önbellek, dış servis | `IFormFile`, `HttpContext` bilmez |
| DataAccess | Sorgu ve kalıcılık | İş kararı vermez |
| Entities | Veri şekli | Davranış içermez |
| Core | Proje bağımsız ortak altyapı | Projeye özgü tip bilmez |

## 3. Belge yükleme ve işleme akışı

```mermaid
sequenceDiagram
    autonumber
    participant RN as Mobil uygulama
    participant API as DocumentsController
    participant BS as DocumentService
    participant FS as Dosya deposu
    participant DB as PostgreSQL
    participant AI as Python AI servisi
    participant RD as Redis

    RN->>API: POST /api/documents (file, JWT)
    API->>BS: UploadAsync(userId, command)
    BS->>BS: Uzantı (.pdf/.docx) ve boyut kontrolü
    BS->>FS: {userId}/{docId}.pdf kaydet
    BS->>DB: Document (Status = Uploaded)
    BS->>AI: POST /process {documentId, storagePath, callbackUrl}
    BS->>DB: Status = Processing
    API-->>RN: 200 DocumentDto

    AI->>FS: Dosyayı oku, başlıkları çıkar
    AI->>API: POST /api/internal/documents/{id}/processing-result (X-Api-Key)
    API->>BS: ApplyProcessingResultAsync
    BS->>DB: DocumentSection ağacı, Status = Ready
    BS->>RD: Eski ağaç önbelleğini sil

    RN->>API: GET /api/documents/{id}/tree
    API->>BS: GetTreeAsync
    BS->>RD: Önbellekte var mı?
    alt yok
        BS->>DB: Bölümleri oku, ağaca dönüştür
        BS->>RD: 30 dk sakla
    end
    API-->>RN: İç içe konu ağacı
```

## 4. Veritabanı (ER diyagramı)

```mermaid
erDiagram
    users ||--o{ user_roles : ""
    roles ||--o{ user_roles : ""
    users ||--o{ documents : "sahibi"
    documents ||--o{ document_sections : "konu ağacı"
    document_sections ||--o{ document_sections : "alt başlık"
    documents ||--o{ audio_tracks : ""
    document_sections |o--o{ audio_tracks : "bölüm sesi"
    documents ||--o{ summaries : ""
    summaries |o--o| audio_tracks : "sesli özet"
    users ||--o{ flashcard_decks : ""
    documents |o--o{ flashcard_decks : "kaynak"
    flashcard_decks ||--o{ flashcards : ""
    users ||--o{ quizzes : ""
    documents ||--o{ quizzes : "kaynak"
    quizzes ||--o{ quiz_questions : ""
    quiz_questions ||--o{ quiz_options : ""
    quizzes ||--o{ quiz_attempts : ""
    users ||--o{ quiz_attempts : ""
    users ||--o{ flashcard_review_states : "tekrar ilerlemesi"
    flashcards ||--o{ flashcard_review_states : ""
    users ||--o{ friendships : "istek gönderen"
    users ||--o{ friendships : "istek alan"

    users {
        uuid Id PK
        varchar FullName
        varchar Email UK
        text PasswordHash
        bool IsActive
        timestamptz LastLoginAt
    }
    roles {
        uuid Id PK
        varchar Name UK "Student, Admin"
    }
    user_roles {
        uuid UserId PK,FK
        uuid RoleId PK,FK
    }
    documents {
        uuid Id PK
        uuid OwnerId FK
        varchar Title
        varchar OriginalFileName
        int FileType "Pdf, Docx"
        bigint FileSizeBytes
        varchar StoragePath
        int Status "Uploaded, Processing, Ready, Failed"
    }
    document_sections {
        uuid Id PK
        uuid DocumentId FK
        uuid ParentSectionId FK "null ise kök"
        varchar Title
        int Level
        int Order
        text Content
    }
    audio_tracks {
        uuid Id PK
        uuid DocumentId FK
        uuid SectionId FK
        int Kind "FullText, Section, Summary, Flashcard"
        varchar VoiceName
        numeric Speed
        varchar StoragePath
        int DurationSeconds
        int Status
    }
    summaries {
        uuid Id PK
        uuid DocumentId FK
        uuid SectionId FK
        int Length "Short, Medium, Long"
        text Text
        uuid AudioTrackId FK
    }
    flashcard_decks {
        uuid Id PK
        uuid OwnerId FK
        uuid DocumentId FK
        varchar Title
        int Visibility "Private, Friends, Public"
    }
    flashcards {
        uuid Id PK
        uuid DeckId FK
        varchar Front
        varchar Back
        int Order
        uuid AudioTrackId FK
    }
    quizzes {
        uuid Id PK
        uuid OwnerId FK
        uuid DocumentId FK
        varchar Title
        int Visibility
    }
    quiz_questions {
        uuid Id PK
        uuid QuizId FK
        varchar Text
        int Order
        text Explanation
    }
    quiz_options {
        uuid Id PK
        uuid QuestionId FK
        varchar Text
        bool IsCorrect
    }
    quiz_attempts {
        uuid Id PK
        uuid QuizId FK
        uuid UserId FK
        int CorrectCount
        int TotalCount
        timestamptz CompletedAt
    }
    flashcard_review_states {
        uuid Id PK
        uuid UserId FK
        uuid FlashcardId FK
        int Box "1-5 Leitner kutusu"
        timestamptz DueAt
        timestamptz LastReviewedAt
        int ReviewCount
        int CorrectCount
        int LapseCount
    }
    friendships {
        uuid Id PK
        uuid RequesterId FK
        uuid AddresseeId FK
        int Status "Pending, Accepted, Rejected, Blocked"
    }
```

Her tabloda ayrıca `CreatedAt` ve `UpdatedAt` vardır (`BaseEntity`).

### Tasarım kararları

- **Guid anahtarlar:** Mobil istemci ve AI servisi Id'leri tahmin edemez; servisler arası taşımada çakışma olmaz.
- **Konu ağacı kendine bağlı tablo:** `document_sections.ParentSectionId`. Ağaç tek sorguda düz liste olarak okunur, bellekte kurulur ve Redis'te tutulur.
- **Ses dosyaları veritabanında değil:** Tabloda yalnızca yol (`StoragePath`) tutulur; dosyalar depoda durur.
- **Gizlilik düzeyi (`Visibility`):** Kart destesi ve testlerde baştan var; işbirlikçi ağ modülü eklenirken şema değişmez.
- **Aralıklı tekrar ilerlemesi kart üzerinde değil ayrı tabloda:** `flashcard_review_states` (kullanıcı + kart başına tek satır, benzersiz indeks). Böylece paylaşılan/kopyalanan destelerde herkesin Leitner kutusu ayrı tutulur; kaydı olmayan kart "yeni" sayılır. `(UserId, DueAt)` indeksi "bugün tekrar edilecek kartlar" ve günlük hatırlatma sorgularını hızlandırır.
- **Silme davranışı:** Belge silinince bölümleri, sesleri ve özetleri cascade ile silinir. Döngüsel cascade yolu olmasın diye bazı ilişkiler `Restrict` ya da `SetNull`'dır.
