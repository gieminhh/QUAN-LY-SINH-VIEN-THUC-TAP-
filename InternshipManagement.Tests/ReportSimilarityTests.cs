using System.Net;
using System.Text.Json;
using InternshipManagement.TestFixtures;
using InternshipManagement.Web.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace InternshipManagement.Tests;

public class ReportSimilarityTests
{
    private static CopyleaksOptions Config() => new() { Enabled = true, Sandbox = true, Email = "fixture@example.test", ApiKey = "fixture-key",
        PublicBaseUrl = "https://reports.example.test/app", WebhookSecret = new string('s', 32) };

    [Fact]
    public void OptionalProviderDefaultsToDisabledSandbox()
    {
        var options = new CopyleaksOptions();
        Assert.False(options.IsConfigured);
        Assert.True(options.Sandbox);
    }

    [Theory]
    [InlineData("http://reports.example.test")]
    [InlineData("https://localhost")]
    [InlineData("https://127.0.0.1")]
    [InlineData("https://10.0.0.1")]
    [InlineData("https://reports.local")]
    [InlineData("https://user:pass@reports.example.test")]
    [InlineData("https://reports.example.test?secret=x")]
    [InlineData("https://reports.example.test#fragment")]
    public void InvalidCallbackConfigurationCannotSend(string url)
    {
        var options = Config(); options.PublicBaseUrl = url;
        Assert.False(options.IsConfigured);
    }

    [Fact]
    public void CallbackTokenIsBoundToOneScanAndRequiresStrongSecret()
    {
        var options = Config(); var token = options.CallbackToken("one");
        Assert.True(options.IsConfigured);
        Assert.True(options.AcceptsToken("one", token));
        Assert.False(options.AcceptsToken("two", token));
        Assert.False(options.AcceptsToken("one", "forged"));
        options.WebhookSecret = "short";
        Assert.False(options.IsConfigured);
        Assert.False(options.AcceptsToken("one", token));
    }

    [Fact]
    public async Task PayloadUsesInternetWithoutSharedIndexingOrAiDetection()
    {
        var config = Config(); using var cache = new MemoryCache(new MemoryCacheOptions());
        var handler = new ProviderHandler(); using var http = new HttpClient(handler);
        var client = new CopyleaksClient(http, cache, Options.Create(config));
        var id = new string('a', 32); var bytes = SimilarityFixtures.Pdf();
        await client.SubmitAsync(id, bytes, ".pdf", default);
        await client.SubmitAsync(id, bytes, ".pdf", default);
        Assert.Equal(1, handler.Logins);
        var body = handler.Payload!.RootElement; var properties = body.GetProperty("properties");
        Assert.Equal(Convert.ToBase64String(bytes), body.GetProperty("base64").GetString());
        Assert.Equal("report-" + id + ".pdf", body.GetProperty("filename").GetString());
        Assert.True(properties.GetProperty("sandbox").GetBoolean());
        Assert.True(properties.GetProperty("scanning").GetProperty("internet").GetBoolean());
        Assert.False(properties.GetProperty("indexing").GetProperty("copyleaksDb").GetBoolean());
        Assert.False(properties.GetProperty("scanning").GetProperty("copyleaksDb").GetProperty("includeOthersSubmissions").GetBoolean());
        Assert.False(properties.GetProperty("aiGeneratedText").GetProperty("detect").GetBoolean());
        Assert.Equal(24, properties.GetProperty("expiration").GetInt32());
        Assert.Equal(config.CallbackToken(id), properties.GetProperty("webhooks").GetProperty("statusHeaders")[0][1].GetString());
        Assert.DoesNotContain(config.WebhookSecret, properties.GetProperty("webhooks").GetProperty("status").GetString());
    }

    [Fact]
    public async Task DisabledClientNeverContactsProvider()
    {
        var config = Config(); config.Enabled = false;
        var handler = new ProviderHandler(); using var http = new HttpClient(handler); using var cache = new MemoryCache(new MemoryCacheOptions());
        var client = new CopyleaksClient(http, cache, Options.Create(config));
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.SubmitAsync(new string('a', 32), SimilarityFixtures.Pdf(), ".pdf", default));
        Assert.Equal(0, handler.Logins);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    public async Task ProviderServerErrorIsAmbiguousDelivery(int status)
    {
        var handler = new ProviderHandler { SubmitStatus = (HttpStatusCode)status };
        using var http = new HttpClient(handler); using var cache = new MemoryCache(new MemoryCacheOptions());
        var client = new CopyleaksClient(http, cache, Options.Create(Config()));
        await Assert.ThrowsAsync<CopyleaksDeliveryException>(() => client.SubmitAsync(new string('a', 32), SimilarityFixtures.Pdf(), ".pdf", default));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("[]")]
    [InlineData("{\"status\":1,\"results\":{\"score\":{\"aggregatedScore\":20}}}")]
    [InlineData("{\"status\":0,\"results\":{\"score\":{\"aggregatedScore\":101}}}")]
    [InlineData("{\"status\":0,\"results\":{\"score\":{\"aggregatedScore\":-1}}}")]
    [InlineData("{\"status\":0,\"results\":{\"score\":{\"aggregatedScore\":\"20\"}}}")]
    public void MissingOrInvalidScoreDoesNotBecomeZero(string json)
        => Assert.Throws<InvalidDataException>(() => ReportSimilarityService.ParseCompleted(JsonDocument.Parse(json).RootElement));

    [Fact]
    public void ActualProviderZeroAndSourceDetailsAreParsedWithoutExecutableLinks()
    {
        var body = JsonDocument.Parse("""{"status":0,"results":{"score":{"aggregatedScore":0},"internet":[{"title":"<script>x</script>","url":"javascript:alert(1)","matchedWords":-1},{"url":"https://example.test/source","matchedWords":12}],"database":[{"title":"private hub"}]}}""").RootElement;
        var result = ReportSimilarityService.ParseCompleted(body);
        Assert.Equal(0m, result.Score); Assert.Equal(2, result.Sources.Count);
        Assert.Null(result.Sources[0].Url); Assert.Equal(0, result.Sources[0].MatchedWords);
        Assert.Equal("https://example.test/source", result.Sources[1].Url);
    }

    [Fact]
    public void ValidPdfAndDocxAreAcceptedAndPathIsRemoved()
    {
        Assert.Equal(("report.pdf", "application/pdf"), SimilarityReportFiles.Validate(SimilarityFixtures.File(SimilarityFixtures.Pdf(), "../../report.pdf")));
        Assert.EndsWith("wordprocessingml.document", SimilarityReportFiles.Validate(SimilarityFixtures.File(SimilarityFixtures.Docx(), "report.docx")).ContentType);
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void DocxMacroExternalRootAndDtdAreRejected(bool macro, bool external, bool dtd)
        => Assert.Throws<InvalidDataException>(() => SimilarityReportFiles.Validate(SimilarityFixtures.File(SimilarityFixtures.Docx(macro, external, dtd), "report.docx")));

    [Fact]
    public void FakePdfAndExecutableAreRejected()
    {
        Assert.Throws<InvalidDataException>(() => SimilarityReportFiles.Validate(SimilarityFixtures.File("%PDF-1.4 fake"u8.ToArray(), "fake.pdf")));
        Assert.Throws<InvalidDataException>(() => SimilarityReportFiles.Validate(SimilarityFixtures.File(SimilarityFixtures.Pdf(), "run.exe")));
    }

    private sealed class ProviderHandler : HttpMessageHandler
    {
        public int Logins;
        public HttpStatusCode SubmitStatus = HttpStatusCode.Created;
        public JsonDocument? Payload;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (request.RequestUri!.Host == "id.copyleaks.com") { Logins++; return new(HttpStatusCode.OK) { Content = new StringContent("{\"access_token\":\"fixture-token\"}") }; }
            Assert.Equal("api.copyleaks.com", request.RequestUri.Host);
            Assert.Equal("fixture-token", request.Headers.Authorization?.Parameter);
            Payload?.Dispose(); Payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            return new(SubmitStatus);
        }
    }
}
