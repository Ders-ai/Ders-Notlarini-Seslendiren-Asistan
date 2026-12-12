namespace SesliAsistan.Business.Options;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string Issuer { get; set; } = "SesliAsistan";
    public string Audience { get; set; } = "SesliAsistan.Mobile";
    /// <summary>En az 32 karakter. Üretimde ortam değişkeni / user-secrets ile verilir.</summary>
    public string Secret { get; set; } = null!;
    public int AccessTokenMinutes { get; set; } = 30;
    public int RefreshTokenDays { get; set; } = 14;
}

public class FileStorageOptions
{
    public const string SectionName = "FileStorage";
    public string RootPath { get; set; } = "storage";
    /// <summary>Fonksiyonel olmayan gereksinim: dosya boyutu ≤ 20 MB.</summary>
    public long MaxFileSizeBytes { get; set; } = 20 * 1024 * 1024;
}

public class TtsOptions
{
    public const string SectionName = "Tts";
    public string Provider { get; set; } = "Mock"; // "Mock" veya "Azure"
    public string AzureApiKey { get; set; } = "";
    public string AzureRegion { get; set; } = "westeurope";
    public string DefaultVoice { get; set; } = "tr-TR-EmelNeural";
    public decimal DefaultSpeed { get; set; } = 1.0m;
}

public class GroqOptions
{
    public const string SectionName = "Groq";
    /// <summary>Üretimde ortam değişkeni / user-secrets ile verilir. Boş bırakılırsa mock üretici kullanılır.</summary>
    public string ApiKey { get; set; } = "";
    /// <summary>
    /// Groq, llama-3.3-70b-versatile modelini 16 Ağustos 2026'da kapattı; yerine önerdiği model kullanılır.
    /// </summary>
    public const string DefaultModel = "openai/gpt-oss-120b";
    public string Model { get; set; } = DefaultModel;
    public int MaxDailyQuizzesPerUser { get; set; } = 10;
}

/// <summary>Hafta 8: Aralıklı tekrar hatırlatması.</summary>
public class ReviewReminderOptions
{
    public const string SectionName = "ReviewReminder";
    public bool Enabled { get; set; } = true;
    /// <summary>Hatırlatmanın gönderileceği saat (UTC). 16 = Türkiye saatiyle 19:00.</summary>
    public int HourUtc { get; set; } = 16;
}

/// <summary>FG-7: Expo telefon bildirimi servisi (ücretsiz). Erişim anahtarı isteğe bağlıdır.</summary>
public class ExpoPushOptions
{
    public const string SectionName = "ExpoPush";
    public bool Enabled { get; set; } = true;
    public string Endpoint { get; set; } = "https://exp.host/--/api/v2/push/send";
    /// <summary>Expo hesabında "push security" açıksa gereken erişim anahtarı; boşsa gönderilmez.</summary>
    public string AccessToken { get; set; } = "";
}
