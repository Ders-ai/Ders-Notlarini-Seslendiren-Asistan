using DersAsistani.Entities.Enums;

namespace DersAsistani.Business.TextProcessing;

/// <summary>
/// Belgeden çıkarılan tek bir metin bloğu (paragraf veya başlık).
/// <see cref="HeadingLevel"/> doluysa blok bir başlıktır (1 = en üst seviye).
/// </summary>
public sealed record TextBlock(string Text, int PageNumber, int? HeadingLevel = null)
{
    public bool IsHeading => HeadingLevel is not null;
}

/// <summary>Metin çıkarıcının ürettiği, okuma sırasındaki bloklar.</summary>
public sealed record ExtractedDocument(IReadOnlyList<TextBlock> Blocks, int PageCount)
{
    public bool HasText => Blocks.Any(b => !string.IsNullOrWhiteSpace(b.Text));
    public bool HasHeadings => Blocks.Any(b => b.IsHeading);
}

/// <summary>Bir dosya türünden (PDF / DOCX) metin ve başlık bilgisini çıkarır.</summary>
public interface ITextExtractor
{
    DocumentFileType FileType { get; }
    ExtractedDocument Extract(Stream content);
}

/// <summary>
/// Kullanıcıya gösterilebilecek (Türkçe) bir nedenle belgenin işlenemediğini bildirir.
/// Ör. taranmış PDF, şifreli dosya, bozuk dosya.
/// </summary>
public sealed class DocumentExtractionException(string message, Exception? inner = null) : Exception(message, inner);
