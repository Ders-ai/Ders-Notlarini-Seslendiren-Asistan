using DersAsistani.Core.DataAccess;
using DersAsistani.Core.Entities;
using DersAsistani.Entities.Documents;
using DersAsistani.Entities.Identity;
using DersAsistani.Entities.Learning;
using DersAsistani.Entities.Social;
using Microsoft.EntityFrameworkCore;

namespace DersAsistani.DataAccess.Context;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IUnitOfWork
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();

    public DbSet<Document> Documents => Set<Document>();
    public DbSet<DocumentSection> DocumentSections => Set<DocumentSection>();
    public DbSet<AudioTrack> AudioTracks => Set<AudioTrack>();
    public DbSet<Summary> Summaries => Set<Summary>();

    public DbSet<FlashcardDeck> FlashcardDecks => Set<FlashcardDeck>();
    public DbSet<Flashcard> Flashcards => Set<Flashcard>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<QuizQuestion> QuizQuestions => Set<QuizQuestion>();
    public DbSet<QuizOption> QuizOptions => Set<QuizOption>();
    public DbSet<QuizAttempt> QuizAttempts => Set<QuizAttempt>();
    public DbSet<FlashcardReviewState> FlashcardReviewStates => Set<FlashcardReviewState>();

    public DbSet<Friendship> Friendships => Set<Friendship>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Configurations klasöründeki tüm IEntityTypeConfiguration sınıflarını uygular.
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Modified)
                entry.Entity.UpdatedAt = DateTime.UtcNow;
        }
        return base.SaveChangesAsync(cancellationToken);
    }
}
