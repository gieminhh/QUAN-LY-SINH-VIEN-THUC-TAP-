using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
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
        uri.Scheme == "https" && !uri.IsLoopback && uri.Host.Contains('.') && !uri.Host.EndsWith(".local") &&
        string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment) && string.IsNullOrEmpty(uri.UserInfo);
    public string CallbackToken(string scanId) => Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(WebhookSecret), Encoding.UTF8.GetBytes(scanId)));
    public bool AcceptsToken(string scanId, string token) => WebhookSecret.Length >= 32 && token.Length == 64 &&
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(CallbackToken(scanId)), Encoding.UTF8.GetBytes(token));
}
public sealed class CopyleaksDeliveryException(Exception inner) : IOException("Provider delivery uncertain.", inner);

public interface ICopyleaksClient
{
    Task SubmitAsync(string scanId, string path, string filename, CancellationToken cancellationToken);
}
public class CopyleaksClient(HttpClient http, IMemoryCache cache, Microsoft.Extensions.Options.IOptions<CopyleaksOptions> options) : ICopyleaksClient
{
    public async Task SubmitAsync(string scanId, string path, string filename, CancellationToken cancellationToken)
    {
        var config = options.Value;
        if (!config.IsConfigured) throw new InvalidOperationException("Copyleaks chưa được cấu hình.");
        if (!cache.TryGetValue<string>("copyleaks-access-token", out var token))
        {
            using var response = await http.PostAsJsonAsync("https://id.copyleaks.com/v3/account/login/api", new { email = config.Email, key = config.ApiKey }, cancellationToken);
            response.EnsureSuccessStatusCode();
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            token = json.RootElement.GetProperty("access_token").GetString();
            if (string.IsNullOrEmpty(token)) throw new InvalidDataException("Copyleaks không trả mã truy cập.");
            cache.Set("copyleaks-access-token", token, TimeSpan.FromHours(1));
        }
        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        if (bytes.Length is 0 or > 15 * 1024 * 1024) throw new InvalidDataException("Tệp kiểm tra không hợp lệ.");
        var payload = new
        {
            base64 = Convert.ToBase64String(bytes), filename,
            properties = new
            {
                sandbox = config.Sandbox, expiration = 24,
                webhooks = new { status = config.PublicBaseUrl.TrimEnd('/') + "/api/copyleaks/" + scanId + "/{STATUS}",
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
        if (result.StatusCode == System.Net.HttpStatusCode.Conflict) return; // Same scan ID was already accepted.
        if (result.StatusCode == System.Net.HttpStatusCode.Unauthorized) cache.Remove("copyleaks-access-token");
        result.EnsureSuccessStatusCode();
    }
}
