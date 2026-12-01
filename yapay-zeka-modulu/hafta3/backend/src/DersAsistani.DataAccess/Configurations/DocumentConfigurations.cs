using DersAsistani.Entities.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DersAsistani.DataAccess.Configurations;

public class DocumentConfiguration : IEntityTypeConfiguration<Document>
{
    public void Configure(EntityTypeBuilder<Document> b)
    {
        b.ToTable("documents");
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
        b.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
        b.Property(x => x.ProcessingError).HasMaxLength(1000);
        b.HasIndex(x => new { x.OwnerId, x.CreatedAt });
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class DocumentSectionConfiguration : IEntityTypeConfiguration<DocumentSection>
{
    public void Configure(EntityTypeBuilder<DocumentSection> b)
    {
        b.ToTable("document_sections");
        b.Property(x => x.Title).HasMaxLength(300).IsRequired();
        b.HasIndex(x => new { x.DocumentId, x.ParentSectionId, x.Order });
        b.HasOne(x => x.Document).WithMany(d => d.Sections).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        // Alt bölümler belge silinirken zaten DocumentId cascade'i ile silinir; döngüsel cascade olmasın diye Restrict.
        b.HasOne(x => x.ParentSection).WithMany(x => x.Children).HasForeignKey(x => x.ParentSectionId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AudioTrackConfiguration : IEntityTypeConfiguration<AudioTrack>
{
    public void Configure(EntityTypeBuilder<AudioTrack> b)
    {
        b.ToTable("audio_tracks");
        b.Property(x => x.VoiceName).HasMaxLength(100).IsRequired();
        b.Property(x => x.Speed).HasPrecision(3, 2);
        b.Property(x => x.StoragePath).HasMaxLength(500);
        b.HasOne(x => x.Document).WithMany(d => d.AudioTracks).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Section).WithMany().HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.SetNull);
    }
}

public class SummaryConfiguration : IEntityTypeConfiguration<Summary>
{
    public void Configure(EntityTypeBuilder<Summary> b)
    {
        b.ToTable("summaries");
        b.Property(x => x.Text).IsRequired();
        b.HasOne(x => x.Document).WithMany(d => d.Summaries).HasForeignKey(x => x.DocumentId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Section).WithMany().HasForeignKey(x => x.SectionId).OnDelete(DeleteBehavior.SetNull);
        b.HasOne(x => x.AudioTrack).WithMany().HasForeignKey(x => x.AudioTrackId).OnDelete(DeleteBehavior.SetNull);
    }
}
