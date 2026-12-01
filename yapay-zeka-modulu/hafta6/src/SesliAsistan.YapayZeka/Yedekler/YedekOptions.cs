namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>
/// Yerel Piper TTS ayarları (appsettings: "Piper").
/// Azure F0 kotası dolduğunda ya da Azure anahtarı yokken devreye girer.
/// </summary>
public class PiperOptions
{
    public const string SectionName = "Piper";

    public bool Enabled { get; set; }

    /// <summary>piper çalıştırılabilir dosyasının yolu (PATH'teyse sadece "piper").</summary>
    public string ExecutablePath { get; set; } = "piper";

    /// <summary>Türkçe ses modeli, örn. models/tr_TR-dfki-medium.onnx</summary>
    public string ModelPath { get; set; } = string.Empty;

    /// <summary>
    /// Doluysa Piper'ın ürettiği WAV, ffmpeg ile MP3'e çevrilir. Böylece TtsService'in
    /// .mp3 / audio/mpeg olarak sakladığı dosya biçimi Azure ile aynı kalır.
    /// </summary>
    public string? FfmpegPath { get; set; } = "ffmpeg";

    public int TimeoutSeconds { get; set; } = 60;
}

/// <summary>Yerel Ollama ayarları (appsettings: "Ollama").</summary>
public class OllamaOptions
{
    public const string SectionName = "Ollama";

    public bool Enabled { get; set; }
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "llama3.1:8b";
    public int TimeoutSeconds { get; set; } = 120;
}

/// <summary>Yedeğe geçiş davranışı (appsettings: "YapayZekaYedek").</summary>
public class YedekDavranisOptions
{
    public const string SectionName = "YapayZekaYedek";

    /// <summary>Birincil servis kota/hata verdiğinde bu süre boyunca doğrudan yedeğe gidilir.</summary>
    public int BirincilBeklemeDakika { get; set; } = 10;

    /// <summary>Eksik kalan sorular için aynı sağlayıcıdan en fazla kaç kez yeniden istenir.</summary>
    public int EksikSoruYenidenDeneme { get; set; } = 2;
}
