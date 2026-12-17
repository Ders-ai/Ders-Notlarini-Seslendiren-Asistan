namespace SesliAsistan.YapayZeka.Yedekler;

/// <summary>Kart ve soru üretiminin ortak Groq istek gövdesi.</summary>
public static class GroqIstek
{
    /// <summary>
    /// Modele gönderilen en fazla metin (karakter). Ücretsiz planda gpt-oss-120b için dakikada 8.000 token sınırı var;
    /// daha uzun bölümlerde istek hiç kabul edilmez.
    /// </summary>
    public const int EnFazlaMetin = 10_000;

    /// <summary>
    /// response_format = json_object bilerek kullanılmaz: noktasız slayt metinlerinde Groq, modelin çıktısını geçersiz
    /// JSON sayıp isteğin tamamını HTTP 400 ile reddediyordu. Cevabı KartIstemi / SoruJson toleranslı biçimde çözümler.
    /// </summary>
    public static Dictionary<string, object> Govde(string model, string sistem, string kullanici, double sicaklik)
    {
        var govde = new Dictionary<string, object>
        {
            ["model"] = model,
            ["messages"] = new[]
            {
                new { role = "system", content = sistem },
                new { role = "user", content = kullanici }
            },
            ["temperature"] = sicaklik
        };
        // Yalnızca gpt-oss modelleri destekler; düşük seviye hem hızlıdır hem token kotasını korur
        if (model.StartsWith("openai/gpt-oss", StringComparison.OrdinalIgnoreCase)) govde["reasoning_effort"] = "low";
        return govde;
    }

    /// <summary>Uzun metni satır ya da kelime sınırından kısaltır.</summary>
    public static string Kisalt(string metin, int enFazla = EnFazlaMetin)
    {
        if (string.IsNullOrEmpty(metin) || metin.Length <= enFazla) return metin ?? string.Empty;
        var sinir = metin.LastIndexOfAny(['\n', ' '], enFazla - 1);
        return metin[..(sinir > enFazla / 2 ? sinir : enFazla)];
    }
}
