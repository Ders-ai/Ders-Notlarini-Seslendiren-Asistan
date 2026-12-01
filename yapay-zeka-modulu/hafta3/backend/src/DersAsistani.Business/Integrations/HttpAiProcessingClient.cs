using System.Net.Http.Json;
using DersAsistani.Business.Abstract;
using DersAsistani.Business.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DersAsistani.Business.Integrations;

/// <summary>
/// Python NLP/TTS servisine "bu belgeyi işle" isteği gönderir. Servis işini bitirince
/// POST /api/internal/documents/{id}/processing-result uç noktasını çağırır.
/// </summary>
public class HttpAiProcessingClient(
    HttpClient http,
    IOptions<AiServiceOptions> options,
    ILogger<HttpAiProcessingClient> logger) : IAiProcessingClient
{
    public async Task<bool> RequestDocumentProcessingAsync(Guid documentId, string storagePath, CancellationToken ct = default)
    {
        var opt = options.Value;
        if (string.IsNullOrWhiteSpace(opt.BaseUrl))
        {
            logger.LogInformation("AiService:BaseUrl boş; {DocumentId} için işleme isteği gönderilmedi.", documentId);
            return false;
        }

        try
        {
            var response = await http.PostAsJsonAsync("process", new
            {
                documentId,
                storagePath,
                callbackUrl = $"{opt.CallbackBaseUrl?.TrimEnd('/')}/api/internal/documents/{documentId}/processing-result"
            }, ct);
            response.EnsureSuccessStatusCode();
            return true;
        }
        catch (HttpRequestException ex)
        {
            // AI servisi kapalıysa yükleme yine başarılı sayılır; belge "Uploaded" durumunda kalır.
            logger.LogWarning(ex, "AI servisine ulaşılamadı ({DocumentId}).", documentId);
            return false;
        }
    }
}
