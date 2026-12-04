using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace InternshipManagement.Web.Services;

public class CopyleaksOptions
{
    public bool Enabled { get; set; }
    public bool Sandbox { get; set; } = true;
    public string Email { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string PublicBaseUrl { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(ApiKey) &&
        WebhookSecret.Length >= 32 && Uri.TryCreate(PublicBaseUrl, UriKind.Absolute, out var uri) &&
        uri.Scheme == "https" && !uri.IsLoopback && uri.Host.Contains('.') &&
        !uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase) &&
        !uri.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase) && !IPAddress.TryParse(uri.Host, out _) &&
        string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && string.IsNullOrEmpty(uri.UserInfo);
    public string CallbackToken(string scanId) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(WebhookSecret), Encoding.UTF8.GetBytes(scanId)));
    public bool AcceptsToken(string scanId, string token) => WebhookSecret.Length >= 32 && token.Length == 64 &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(CallbackToken(scanId)), Encoding.UTF8.GetBytes(token));
}

public sealed class CopyleaksDeliveryException(Exception inner) : IOException("Provider delivery uncertain.", inner);

public interface ICopyleaksClient
{
    Task SubmitAsync(string scanId, byte[] bytes, string extension, CancellationToken cancellationToken);
}

public sealed class CopyleaksClient(HttpClient http, IMemoryCache cache, IOptions<CopyleaksOptions> options) : ICopyleaksClient
{
    public async Task SubmitAsync(string scanId, byte[] bytes, string extension, CancellationToken cancellationToken)
    {
        var config = options.Value;
        if (!config.IsConfigured) throw new InvalidOperationException("Copyleaks chưa được cấu hình.");
        if (scanId.Length != 32 || !scanId.All(Uri.IsHexDigit) || extension is not (".pdf" or ".docx") || bytes.Length is 0 or > 15 * 1024 * 1024)
            throw new InvalidDataException("Tệp hoặc mã kiểm tra không hợp lệ.");
        // Separate cached credentials when configuration changes; never log this key.
        var cacheKey = "copyleaks-token-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(config.Email + "\n" + config.ApiKey)));
        if (!cache.TryGetValue<string>(cacheKey, out var token))
        {
            using var response = await http.PostAsJsonAsync("https://id.copyleaks.com/v3/account/login/api", new { email = config.Email, key = config.ApiKey }, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            if (!json.RootElement.TryGetProperty("access_token", out var field) || field.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(field.GetString()))
                throw new InvalidDataException("Copyleaks không trả mã truy cập.");
            token = field.GetString()!;
            cache.Set(cacheKey, token, TimeSpan.FromHours(1));
        }
        var payload = new
        {
            base64 = Convert.ToBase64String(bytes), filename = "report-" + scanId + extension,
            properties = new
            {
                sandbox = config.Sandbox, expiration = 24, developerPayload = scanId,
                webhooks = new { status = config.PublicBaseUrl.TrimEnd('/') + "/api/report-similarity/copyleaks/" + scanId + "/{STATUS}",
                    statusHeaders = new[] { new[] { "X-Copyleaks-Token", config.CallbackToken(scanId) } } },
                scanning = new { internet = true, copyleaksDb = new { includeMySubmissions = false, includeOthersSubmissions = false } },
                indexing = new { copyleaksDb = false },
                exclude = new { quotes = true, citations = true, references = true, tableOfContents = true },
                aiGeneratedText = new { detect = false }
            }
        };
        using var request = new HttpRequestMessage(HttpMethod.Put, "https://api.copyleaks.com/v3/scans/submit/file/" + scanId);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(payload);
        HttpResponseMessage responseMessage;
        try { responseMessage = await http.SendAsync(request, cancellationToken); }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        { throw new CopyleaksDeliveryException(ex); }
        using var result = responseMessage;
        if (result.StatusCode == HttpStatusCode.Conflict) return; // Same scan ID already exists; await its callback.
        if ((int)result.StatusCode >= 500)
            throw new CopyleaksDeliveryException(new HttpRequestException("Provider server response after submission."));
        if (result.StatusCode == HttpStatusCode.Unauthorized) cache.Remove(cacheKey);
        result.EnsureSuccessStatusCode();
    }
}
