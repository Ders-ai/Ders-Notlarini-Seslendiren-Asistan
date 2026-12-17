using SesliAsistan.Entities.Common;
using SesliAsistan.Entities.Enums;

namespace SesliAsistan.Entities.Entities;

/// <summary>FG-3: Üretilmiş ses dosyası. ContentHash + Voice + Speed ile önbellek anahtarı oluşturulur.</summary>
public class AudioAsset : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public Guid? SectionId { get; set; }
    public Guid? SummaryId { get; set; }

    public string Voice { get; set; } = null!;
    public decimal Speed { get; set; } = 1.0m;
    public string ContentHash { get; set; } = null!;
    public string StorageKey { get; set; } = null!;
    public int DurationSeconds { get; set; }
}

/// <summary>FG-3: "Kaldığı yerden devam" için dinleme konumu.</summary>
public class ListeningProgress : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public Guid? SectionId { get; set; }
    public int PositionSeconds { get; set; }
}

/// <summary>FG-4: Sesli özet.</summary>
public class Summary : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public SummaryLength Length { get; set; }
    public string Content { get; set; } = null!;
    public PrivacyLevel Privacy { get; set; } = PrivacyLevel.Private;
    /// <summary>Özetin üretildiği bölüm. Bu alan eklenmeden önceki kayıtlarda boş.</summary>
    public Guid? SectionId { get; set; }
    /// <summary>
    /// Yapay zekâ özetinde bölüm metninin SHA-256 özeti (hex). Aynı bölüm, uzunluk ve metin için tekrar üretim
    /// yapılmaz. TextRank yedeğiyle üretilen özette boştur: önbellek sayılmaz, bir sonraki istekte yapay zekâ yeniden denenir.
    /// </summary>
    public string? SourceHash { get; set; }
    /// <summary>Özeti üreten yöntem: "Groq" ya da "TextRank". Eski kayıtlarda boş.</summary>
    public string? Source { get; set; }
}

/// <summary>FG-6: Bilgi kartı destesi.</summary>
public class FlashcardDeck : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public string Title { get; set; } = null!;
    public PrivacyLevel Privacy { get; set; } = PrivacyLevel.Private;
    public ICollection<Flashcard> Cards { get; set; } = new List<Flashcard>();
}

public class Flashcard : BaseEntity
{
    public Guid DeckId { get; set; }
    public FlashcardDeck Deck { get; set; } = null!;
    public string Front { get; set; } = null!;
    public string Back { get; set; } = null!;
    public int OrderIndex { get; set; }

    /// <summary>
    /// Tanım bir kalıpla bulunamayıp kavramın geçtiği cümleden alındıysa true: mobilde "Düzenlemeniz önerilir"
    /// etiketiyle gösterilir, kullanıcı kartı düzenleyince false olur.
    /// </summary>
    public bool NeedsReview { get; set; }
}

/// <summary>
/// Hafta 7: Kullanıcının düzelttiği bilgi kartının önceki ve yeni hâli. Tanım kalıplarını geliştirmek için saklanır;
/// kart veya hesap silinse de kayıt anonim olarak kalır (ilgili kimlikler boşaltılır).
/// </summary>
public class FlashcardCorrection : BaseEntity
{
    public Guid? FlashcardId { get; set; }
    public Flashcard? Flashcard { get; set; }
    public Guid? UserId { get; set; }
    public User? User { get; set; }
    public string OldFront { get; set; } = null!;
    public string OldBack { get; set; } = null!;
    public string NewFront { get; set; } = null!;
    public string NewBack { get; set; } = null!;

    /// <summary>Düzeltme öncesinde kart "Düzenlemeniz önerilir" etiketli miydi (kalıpla bulunamayan tanım).</summary>
    public bool WasFlagged { get; set; }
}

/// <summary>
/// Hafta 8: Kullanıcının bir bilgi kartındaki aralıklı tekrar (Leitner) ilerlemesi. Kullanıcı ve kart başına tek satır
/// tutulur; böylece paylaşılan veya kopyalanan destelerde her kullanıcının ilerlemesi birbirinden bağımsızdır.
/// Kaydı olmayan kart o kullanıcı için "yeni" kabul edilir.
/// </summary>
public class FlashcardReviewState : BaseEntity
{
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid FlashcardId { get; set; }
    public Flashcard Flashcard { get; set; } = null!;

    /// <summary>1–5 arası Leitner kutusu. Doğru cevapta bir üst kutuya, yanlışta 1. kutuya geçer.</summary>
    public int Box { get; set; } = 1;
    /// <summary>Kartın bir sonraki tekrar zamanı (UTC).</summary>
    public DateTime DueAt { get; set; }
    public DateTime? LastReviewedAt { get; set; }
    public int ReviewCount { get; set; }
    public int CorrectCount { get; set; }
    /// <summary>Kartın kaç kez "unutulup" üst kutudan 1. kutuya geri döndüğü (zorlanılan kartları göstermek için).</summary>
    public int LapseCount { get; set; }
}

/// <summary>FG-6: GenAI ile üretilen çoktan seçmeli test.</summary>
public class Quiz : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public Guid? SectionId { get; set; }
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public string Title { get; set; } = null!;
    public QuizStatus Status { get; set; } = QuizStatus.Pending;
    public PrivacyLevel Privacy { get; set; } = PrivacyLevel.Private;
    public ICollection<QuizQuestion> Questions { get; set; } = new List<QuizQuestion>();
}

public class QuizQuestion : BaseEntity
{
    public Guid QuizId { get; set; }
    public Quiz Quiz { get; set; } = null!;
    public string QuestionText { get; set; } = null!;
    /// <summary>Seçenekler JSON dizi olarak saklanır (PostgreSQL jsonb).</summary>
    public string OptionsJson { get; set; } = "[]";
    public int CorrectOptionIndex { get; set; }
    public string? Explanation { get; set; }
    public int OrderIndex { get; set; }
}

/// <summary>FG-6: Başarı geçmişi.</summary>
public class QuizAttempt : BaseEntity
{
    public Guid QuizId { get; set; }
    public Quiz Quiz { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public int CorrectCount { get; set; }
    public int TotalQuestions { get; set; }
    public DateTime CompletedAt { get; set; }
}
