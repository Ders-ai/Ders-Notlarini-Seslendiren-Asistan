using DersAsistani.Entities.Enums;

namespace DersAsistani.Entities.Dtos;

public record DocumentDto(
    Guid Id,
    string Title,
    string OriginalFileName,
    DocumentFileType FileType,
    long FileSizeBytes,
    DocumentStatus Status,
    DateTime CreatedAt,
    /// <summary>Belge "Failed" ise kullanıcıya gösterilecek neden (ör. taranmış PDF).</summary>
    string? ProcessingError = null);

/// <summary>Konu ağacının istemciye giden hali (iç içe).</summary>
public record SectionNodeDto(Guid Id, string Title, int Level, int Order, IReadOnlyList<SectionNodeDto> Children);

/// <summary>Seçilen bölümün metni; mobil uygulama bunu seslendirme (TTS) için kullanır.</summary>
public record SectionContentDto(Guid Id, Guid DocumentId, string Title, int Level, string Content);

/// <summary>Business katmanı ASP.NET'e bağımlı olmasın diye IFormFile yerine bu model kullanılır.</summary>
public record UploadDocumentCommand(string Title, string FileName, long Length, Stream Content);

/// <summary>Belge ayrıştırma sonucu (backend içi metin çıkarıcı veya Python servisinin geri çağrısı).</summary>
public record SectionInput(string Title, string Content, IReadOnlyList<SectionInput>? Children);

public record ProcessingResultRequest(bool Success, string? Error, IReadOnlyList<SectionInput>? Sections);
