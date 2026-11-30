using DersAsistani.Core.Entities;
using DersAsistani.Entities.Documents;
using DersAsistani.Entities.Enums;
using DersAsistani.Entities.Identity;

namespace DersAsistani.Entities.Learning;

public class FlashcardDeck : BaseEntity
{
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public Guid? DocumentId { get; set; }
    public Document? Document { get; set; }

    public string Title { get; set; } = null!;
    public Visibility Visibility { get; set; } = Visibility.Private;
    public ICollection<Flashcard> Cards { get; set; } = new List<Flashcard>();
}

public class Flashcard : BaseEntity
{
    public Guid DeckId { get; set; }
    public FlashcardDeck Deck { get; set; } = null!;

    public string Front { get; set; } = null!;
    public string Back { get; set; } = null!;
    public int Order { get; set; }
    public Guid? AudioTrackId { get; set; }
    public AudioTrack? AudioTrack { get; set; }
}

/// <summary>GenAI ile belgeden üretilen test.</summary>
public class Quiz : BaseEntity
{
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;

    public string Title { get; set; } = null!;
    public Visibility Visibility { get; set; } = Visibility.Private;
    public ICollection<QuizQuestion> Questions { get; set; } = new List<QuizQuestion>();
}

public class QuizQuestion : BaseEntity
{
    public Guid QuizId { get; set; }
    public Quiz Quiz { get; set; } = null!;

    public string Text { get; set; } = null!;
    public int Order { get; set; }
    public string? Explanation { get; set; }
    public ICollection<QuizOption> Options { get; set; } = new List<QuizOption>();
}

public class QuizOption : BaseEntity
{
    public Guid QuestionId { get; set; }
    public QuizQuestion Question { get; set; } = null!;

    public string Text { get; set; } = null!;
    public bool IsCorrect { get; set; }
}

public class QuizAttempt : BaseEntity
{
    public Guid QuizId { get; set; }
    public Quiz Quiz { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public int CorrectCount { get; set; }
    public int TotalCount { get; set; }
    public DateTime? CompletedAt { get; set; }
}

/// <summary>
/// Aralıklı tekrar (Leitner kutu sistemi) için bir kullanıcının bir karttaki ilerlemesi.
/// Paylaşılan / kopyalanan destelerde her kullanıcının ilerlemesi ayrı tutulur.
/// Kayıt yoksa kart o kullanıcı için "yeni" kabul edilir (1. kutu, hemen tekrar edilebilir).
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
    /// <summary>Kartın kaç kez "unutulup" 1. kutuya geri döndüğü (zorlanılan kartları göstermek için).</summary>
    public int LapseCount { get; set; }
}
