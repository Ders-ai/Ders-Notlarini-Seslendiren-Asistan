namespace DersAsistani.Business.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = null!;
    public string Audience { get; set; } = null!;
    /// <summary>En az 32 karakter. Gerçek değer appsettings'e değil, user-secrets / ortam değişkenine yazılır.</summary>
    public string SecretKey { get; set; } = null!;
    public int AccessTokenMinutes { get; set; } = 60;
}

public class StorageOptions
{
    public const string SectionName = "Storage";
    public string RootPath { get; set; } = "storage";
    public int MaxFileSizeMb { get; set; } = 20;
}

public class AiServiceOptions
{
    public const string SectionName = "AiService";
    /// <summary>
    /// İsteğe bağlı dış (Python) NLP servisinin adresi. Boşsa belgeler backend içinde
    /// (PdfPig + OpenXML SDK) işlenir; doluysa işleme isteği bu servise gönderilir.
    /// </summary>
    public string? BaseUrl { get; set; }
    /// <summary>AI servisinin sonuçları geri gönderirken X-Api-Key başlığında kullanacağı ortak anahtar.</summary>
    public string CallbackApiKey { get; set; } = null!;
    /// <summary>AI servisinin geri çağıracağı backend adresi (ör. http://api:8080).</summary>
    public string? CallbackBaseUrl { get; set; }
}

public class ReviewReminderOptions
{
    public const string SectionName = "ReviewReminder";
    public bool Enabled { get; set; } = true;
    /// <summary>Hatırlatmanın gönderileceği saat (UTC). 16 = Türkiye saatiyle 19:00.</summary>
    public int HourUtc { get; set; } = 16;
}
