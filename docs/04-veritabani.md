# 4. Veritabanı Modeli (Hafta 3)

Gereksinim Analizi Dokümanındaki modüller esas alınarak ilişkisel bir model hazırlanmıştır. Model EF Core
"Code-First" yaklaşımıyla kodlanmış; tablo adları, alan uzunlukları, indeksler ve ilişkiler
`SesliAsistan.DataAccess/Configurations` altındaki Fluent API sınıflarında tanımlanmıştır.
Veritabanı PostgreSQL 16'dır. Şu anki modelde **24 tablo** vardır.

## Modül Grupları

| Modül | Tablolar | Gereksinim |
|---|---|---|
| Hesap | `users`, `refresh_tokens`, `password_reset_codes` | FG-1 |
| Belge ve ses | `documents`, `document_sections` (konu ağacı), `audio_assets`, `listening_progress` | FG-2, FG-3, FG-5 |
| Öğrenme içeriği | `summaries`, `flashcard_decks`, `flashcards`, `flashcard_corrections`, `flashcard_review_states`, `quizzes`, `quiz_questions`, `quiz_attempts` | FG-4, FG-6 |
| İşbirlikçi ağ | `friendships`, `study_groups`, `group_members`, `group_messages` (grup sohbeti), `shared_contents`, `notifications`, `device_tokens` | FG-7 |
| Yönetim | `content_reports`, `admin_actions` | FG-8 |

## ER Diyagramı

Her tabloda ayrıca `CreatedAt` ve `UpdatedAt` alanları vardır (diyagramda gösterilmemiştir).

```mermaid
erDiagram
    users ||--o{ refresh_tokens : "oturum"
    users ||--o{ password_reset_codes : "şifre sıfırlama"
    users ||--o{ documents : "yükler"
    documents ||--o{ document_sections : "konu ağacı"
    document_sections ||--o{ document_sections : "üst başlık"
    documents ||--o{ audio_assets : "ses önbelleği"
    users ||--o{ listening_progress : "dinler"
    documents ||--o{ listening_progress : "kaldığı yer"
    documents ||--o{ summaries : "özet"
    users ||--o{ summaries : "sahip"
    documents ||--o{ flashcard_decks : "deste"
    users ||--o{ flashcard_decks : "sahip"
    flashcard_decks ||--o{ flashcards : "kart"
    flashcards ||--o{ flashcard_corrections : "düzeltme"
    flashcards ||--o{ flashcard_review_states : "tekrar ilerlemesi"
    users ||--o{ flashcard_review_states : "kendi ilerlemesi"
    documents ||--o{ quizzes : "test"
    users ||--o{ quizzes : "sahip"
    quizzes ||--o{ quiz_questions : "soru"
    quizzes ||--o{ quiz_attempts : "deneme"
    users ||--o{ quiz_attempts : "çözer"
    users ||--o{ friendships : "istek gönderen"
    users ||--o{ friendships : "istek alan"
    users ||--o{ study_groups : "kurucu"
    study_groups ||--o{ group_members : "üye"
    users ||--o{ group_members : "katılır"
    study_groups ||--o{ group_messages : "sohbet"
    users ||--o{ group_messages : "yazar"
    users ||--o{ shared_contents : "paylaşır"
    study_groups |o--o{ shared_contents : "grup paylaşımı"
    shared_contents ||--o{ content_reports : "şikâyet"
    users ||--o{ content_reports : "şikâyet eden"
    users ||--o{ notifications : "alır"
    users ||--o{ device_tokens : "telefon"
    users ||--o{ admin_actions : "yönetici"

    users {
        uuid Id PK
        string Email UK
        string PasswordHash
        string FullName
        string Role "Student / Admin"
        string PreferredVoice
        decimal PlaybackSpeed
        bool IsActive
        bool IsSuspended
        datetime SuspensionExpiresAt
        bool NotifyFriendRequests "push tercihleri (5 alan)"
        bool IsDeleted "yumuşak silme"
    }
    refresh_tokens {
        uuid Id PK
        uuid UserId FK
        string TokenHash UK "SHA-256"
        datetime ExpiresAt
        datetime RevokedAt
        string ReplacedByTokenHash
    }
    password_reset_codes {
        uuid Id PK
        uuid UserId FK
        string CodeHash "SHA-256"
        datetime ExpiresAt
        int FailedAttempts
        bool IsUsed
    }
    documents {
        uuid Id PK
        uuid OwnerId FK
        string Title
        string OriginalFileName
        string FileType "Pdf / Docx"
        long FileSizeBytes
        string StoragePath
        string Status "Uploaded / Processing / Ready / Failed"
        bool IsDeleted "yumuşak silme"
    }
    document_sections {
        uuid Id PK
        uuid DocumentId FK
        uuid ParentId FK "kendine referans"
        string Title
        int Level
        int OrderIndex
        text Content
    }
    audio_assets {
        uuid Id PK
        uuid DocumentId FK
        uuid SectionId
        uuid SummaryId
        string ContentHash "UK: hash + ses + hız"
        string Voice
        decimal Speed
        string StorageKey
        int DurationSeconds
    }
    listening_progress {
        uuid Id PK
        uuid UserId FK "UK: kullanıcı + belge"
        uuid DocumentId FK
        uuid SectionId
        int PositionSeconds
    }
    summaries {
        uuid Id PK
        uuid DocumentId FK
        uuid OwnerId FK
        string Length "Short / Medium / Detailed"
        text Content
        string Privacy
    }
    flashcard_decks {
        uuid Id PK
        uuid DocumentId FK
        uuid OwnerId FK
        string Title
        string Privacy
    }
    flashcards {
        uuid Id PK
        uuid DeckId FK
        string Front
        string Back
        int OrderIndex
        bool NeedsReview "düşük güvenli tanım"
    }
    flashcard_corrections {
        uuid Id PK
        uuid FlashcardId FK "kart silinince boşalır"
        uuid UserId FK "hesap silinince boşalır"
        string OldFront
        string OldBack
        string NewFront
        string NewBack
        bool WasFlagged "düzeltme öncesi etiketli miydi"
    }
    flashcard_review_states {
        uuid Id PK
        uuid UserId FK
        uuid FlashcardId FK
        int Box "1-5 (CHECK)"
        datetime DueAt "sonraki tekrar"
        datetime LastReviewedAt
        int ReviewCount
        int CorrectCount
        int LapseCount "unutma sayısı"
    }
    quizzes {
        uuid Id PK
        uuid DocumentId FK
        uuid OwnerId FK
        uuid SectionId
        string Title
        string Status "Pending / Ready / Failed"
        string Privacy
    }
    quiz_questions {
        uuid Id PK
        uuid QuizId FK
        string QuestionText
        jsonb OptionsJson
        int CorrectOptionIndex
        string Explanation
        int OrderIndex
    }
    quiz_attempts {
        uuid Id PK
        uuid QuizId FK
        uuid UserId FK
        int CorrectCount
        int TotalQuestions
        datetime CompletedAt
    }
    friendships {
        uuid Id PK
        uuid RequesterId FK
        uuid AddresseeId FK
        string Status "Pending / Accepted / Rejected / Blocked"
    }
    study_groups {
        uuid Id PK
        uuid OwnerId FK
        string Name
        string Description
        string InviteCode UK
    }
    group_members {
        uuid Id PK
        uuid GroupId FK "UK: grup + kullanıcı"
        uuid UserId FK
        int Role "Member / Owner"
    }
    group_messages {
        uuid Id PK
        uuid GroupId FK
        uuid SenderId FK
        string Text "en fazla 2000 karakter"
    }
    shared_contents {
        uuid Id PK
        uuid OwnerId FK
        uuid GroupId FK
        string ContentType "Summary / FlashcardDeck / Quiz"
        uuid ContentId
        string Title
        string Privacy "Private / Friends / Group / Public"
        int ReportCount
        bool IsUnderReview
        bool IsRemoved
    }
    content_reports {
        uuid Id PK
        uuid SharedContentId FK
        uuid ReporterId FK
        uuid ReviewedById
        string Reason
        string Status
    }
    notifications {
        uuid Id PK
        uuid UserId FK
        string Title
        string Message
        bool IsRead
        string Type "FriendRequest / GroupShare / QuizReady / ..."
        uuid TargetId "bildirime dokununca açılacak kayıt"
    }
    device_tokens {
        uuid Id PK
        uuid UserId FK
        string Token UK "Expo push anahtarı"
        string Platform "android / ios"
    }
    admin_actions {
        uuid Id PK
        uuid AdminId FK
        string ActionType
        string TargetType
        uuid TargetId
        string Reason
    }
```

## Önemli Tasarım Kararları

- **UUID birincil anahtarlar:** Kimlikler tahmin edilemez; URL'de kimlik değiştirilerek başka kullanıcının kaydına
  erişme (IDOR) riski azalır.
- **Konu ağacı için kendine referans:** `document_sections.ParentId` aynı tabloya işaret eder; sınırsız derinlikte
  başlık hiyerarşisi tek tabloda tutulur (FG-5).
- **Yumuşak silme:** `users` ve `documents` tablolarında `IsDeleted` alanı ve global sorgu filtresi vardır; KVKK
  kapsamındaki hesap silme talebi bu yolla karşılanır.
- **Ses önbelleği:** `audio_assets` tablosunda (`ContentHash`, `Voice`, `Speed`) benzersizdir; aynı metin aynı ses
  ve hızla ikinci kez istendiğinde TTS servisi çağrılmaz.
- **Polimorfik paylaşım:** `shared_contents` tablosu `ContentType` + `ContentId` ile özet, deste veya testi tek
  tabloda tutar; gizlilik düzeyi burada saklanır (FG-7).
- **Tek arkadaşlık kaydı:** İki kullanıcı arasında yönü ne olursa olsun tek kayıt bulunur
  (`LEAST/GREATEST` ifade indeksi).
- **Okunabilirlik:** Enum alanlar veritabanına metin olarak yazılır (ör. `"Ready"`); test seçenekleri `jsonb`
  tipindedir.
- **Zaman damgaları UTC:** Tüm tarihler UTC üretilir; `timestamp with time zone` alanlarına uyum için bir değer
  dönüştürücü kullanılır.

## İndeksler

| Tablo | İndeks | Amaç |
|---|---|---|
| `users` | `Email` (benzersiz) | Giriş ve kayıt kontrolü |
| `refresh_tokens` | `TokenHash` (benzersiz) | Anahtar doğrulama |
| `password_reset_codes` | (`UserId`, `ExpiresAt`) | Geçerli kodu bulma |
| `documents` | (`OwnerId`, `CreatedAt`) | "Belgelerim" listesi |
| `document_sections` | (`DocumentId`, `OrderIndex`) | Konu ağacını sıralı okuma |
| `audio_assets` | (`ContentHash`, `Voice`, `Speed`) benzersiz | Ses önbelleği |
| `listening_progress` | (`UserId`, `DocumentId`) benzersiz | Kaldığı yer (upsert) |
| `quiz_attempts` | (`UserId`, `CompletedAt`) | Başarı geçmişi |
| `friendships` | (`RequesterId`, `AddresseeId`) benzersiz + kullanıcı çifti ifade indeksi | Çift kaydı engelleme |
| `study_groups` | `InviteCode` (benzersiz) | Davet koduyla katılım |
| `group_members` | (`GroupId`, `UserId`) benzersiz | Tekrarlı üyeliği engelleme |
| `group_messages` | (`GroupId`, `CreatedAt`) | Grup sohbetini zamana göre sayfalama |
| `shared_contents` | (`ContentType`, `ContentId`), (`Privacy`, `CreatedAt`) | Paylaşım arama ve akış sorgusu |
| `notifications` | (`UserId`, `IsRead`) | Okunmamış bildirimler |
| `device_tokens` | `Token` (benzersiz), `UserId` | Cihaz kaydı ve kullanıcının cihazlarına gönderim |
| `flashcard_corrections` | `CreatedAt`, `FlashcardId`, `UserId` | Düzeltmeleri tarih aralığıyla toplu inceleme |
| `flashcard_review_states` | (`UserId`, `FlashcardId`) benzersiz, (`UserId`, `DueAt`) | Kart başına tek ilerleme kaydı; "bugün tekrar et" listesi ve günlük hatırlatma sorgusu |

## Migration Geçmişi

| Migration | Hafta | Değişiklik |
|---|---|---|
| `InitialCreate` | 3–4 | Hesap, belge, ses, öğrenme ve sosyal tablolar; şifre sıfırlama kodları |
| `Hafta5_FlashcardsAndQuizzes` | 5 | Testlere `SectionId` ve `Status` alanları |
| `Hafta6_SocialNetworkAndModeration` | 6 | `admin_actions` tablosu; kullanıcı askı alanları; grup davet kodu; paylaşım başlığı, şikâyet sayacı ve inceleme/kaldırma alanları; akış indeksi |
| `Hafta6_FriendshipPairUniqueIndex` | 6 | Kullanıcı çifti başına tek arkadaşlık kaydı |
| `Hafta7_PushNotificationsAndCardReview` | 7 | `device_tokens` tablosu; bildirim türü ve hedefi; kullanıcı bildirim tercihleri; `flashcards.NeedsReview` |
| `Hafta7_FlashcardCorrections` | 7 | `flashcard_corrections` tablosu: düzeltilen kartların eski ve yeni hâli (tanım kalıplarını geliştirmek için) |
| `Hafta8_FlashcardReviewStates` | 8 | `flashcard_review_states` tablosu (Leitner aralıklı tekrar); kutu için 1–5 `CHECK` kısıtı |

Veritabanını oluşturmak için:

```bash
docker compose up -d
dotnet ef database update -p src/SesliAsistan.DataAccess -s src/SesliAsistan.API
```
