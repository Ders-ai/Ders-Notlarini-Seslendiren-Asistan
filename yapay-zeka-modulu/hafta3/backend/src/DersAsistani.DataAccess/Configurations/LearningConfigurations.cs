using DersAsistani.Entities.Learning;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DersAsistani.DataAccess.Configurations;

public class FlashcardDeckConfiguration : IEntityTypeConfiguration<FlashcardDeck>
{
    public void Configure(EntityTypeBuilder<FlashcardDeck> b)
    {
        b.ToTable("flashcard_decks");
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class FlashcardConfiguration : IEntityTypeConfiguration<Flashcard>
{
    public void Configure(EntityTypeBuilder<Flashcard> b)
    {
        b.ToTable("flashcards");
        b.Property(x => x.Front).HasMaxLength(1000).IsRequired();
        b.Property(x => x.Back).HasMaxLength(2000).IsRequired();
        b.HasOne(x => x.Deck).WithMany(d => d.Cards).HasForeignKey(x => x.DeckId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.AudioTrack).WithMany().HasForeignKey(x => x.AudioTrackId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class QuizConfiguration : IEntityTypeConfiguration<Quiz>
{
    public void Configure(EntityTypeBuilder<Quiz> b)
    {
        b.ToTable("quizzes");
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
        // Kullanıcı silinince quiz Owner üzerinden silinir; ikinci cascade yolu açılmasın diye Restrict.
        b.HasOne(x => x.Document).WithMany().HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class QuizQuestionConfiguration : IEntityTypeConfiguration<QuizQuestion>
{
    public void Configure(EntityTypeBuilder<QuizQuestion> b)
    {
        b.ToTable("quiz_questions");
        b.Property(x => x.Text).HasMaxLength(2000).IsRequired();
        b.HasOne(x => x.Quiz).WithMany(q => q.Questions).HasForeignKey(x => x.QuizId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class QuizOptionConfiguration : IEntityTypeConfiguration<QuizOption>
{
    public void Configure(EntityTypeBuilder<QuizOption> b)
    {
        b.ToTable("quiz_options");
        b.Property(x => x.Text).HasMaxLength(1000).IsRequired();
        b.HasOne(x => x.Question).WithMany(q => q.Options).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class QuizAttemptConfiguration : IEntityTypeConfiguration<QuizAttempt>
{
    public void Configure(EntityTypeBuilder<QuizAttempt> b)
    {
        b.ToTable("quiz_attempts");
        b.HasOne(x => x.Quiz).WithMany().HasForeignKey(x => x.QuizId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class FlashcardReviewStateConfiguration : IEntityTypeConfiguration<FlashcardReviewState>
{
    public void Configure(EntityTypeBuilder<FlashcardReviewState> b)
    {
        b.ToTable("flashcard_review_states", t =>
            t.HasCheckConstraint("ck_flashcard_review_states_box", "\"Box\" BETWEEN 1 AND 5"));
        // Bir kullanıcının bir kart için tek ilerleme kaydı olur.
        b.HasIndex(x => new { x.UserId, x.FlashcardId }).IsUnique();
        // "Bugün tekrar edilecek kartlar" sorgusu ve günlük hatırlatma bu indeksi kullanır.
        b.HasIndex(x => new { x.UserId, x.DueAt });
        b.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Flashcard).WithMany().HasForeignKey(x => x.FlashcardId).OnDelete(DeleteBehavior.Cascade);
    }
}
