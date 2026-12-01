using DersAsistani.Core.Entities;
using DersAsistani.Entities.Enums;
using DersAsistani.Entities.Identity;

namespace DersAsistani.Entities.Documents;

/// <summary>Öğrencinin yüklediği ders notu (PDF / DOCX).</summary>
public class Document : BaseEntity
{
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;

    public string Title { get; set; } = null!;
    public string OriginalFileName { get; set; } = null!;
    public DocumentFileType FileType { get; set; }
    public long FileSizeBytes { get; set; }
    public string StoragePath { get; set; } = null!;
    public DocumentStatus Status { get; set; } = DocumentStatus.Uploaded;
    public string? ProcessingError { get; set; }

    public ICollection<DocumentSection> Sections { get; set; } = new List<DocumentSection>();
    public ICollection<AudioTrack> AudioTracks { get; set; } = new List<AudioTrack>();
    public ICollection<Summary> Summaries { get; set; } = new List<Summary>();
}

/// <summary>
/// Konu ağacı (zihin haritası) düğümü. ParentSectionId ile kendine bağlanan (self-referencing) bir ağaçtır;
/// kök başlıkların ParentSectionId değeri null'dır.
/// </summary>
public class DocumentSection : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;

    public Guid? ParentSectionId { get; set; }
    public DocumentSection? ParentSection { get; set; }
    public ICollection<DocumentSection> Children { get; set; } = new List<DocumentSection>();

    public string Title { get; set; } = null!;
    public int Level { get; set; }
    public int Order { get; set; }
    public string Content { get; set; } = string.Empty;
}

/// <summary>TTS ile üretilmiş ses dosyası (tam metin, bölüm, özet veya kart).</summary>
public class AudioTrack : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public Guid? SectionId { get; set; }
    public DocumentSection? Section { get; set; }

    public AudioKind Kind { get; set; }
    public string VoiceName { get; set; } = null!;
    public decimal Speed { get; set; } = 1.0m;
    public string? StoragePath { get; set; }
    public int? DurationSeconds { get; set; }
    public ProcessingStatus Status { get; set; } = ProcessingStatus.Pending;
}

/// <summary>NLP ile çıkarılan sesli özet metni.</summary>
public class Summary : BaseEntity
{
    public Guid DocumentId { get; set; }
    public Document Document { get; set; } = null!;
    public Guid? SectionId { get; set; }
    public DocumentSection? Section { get; set; }

    public SummaryLength Length { get; set; }
    public string Text { get; set; } = null!;
    public Guid? AudioTrackId { get; set; }
    public AudioTrack? AudioTrack { get; set; }
}
