using System.Net;
using System.Text;
using System.Text.Json;
using Azure.Core;
using GuitarChordHelper.Web;
using Microsoft.Extensions.Configuration;

namespace GuitarChordHelper.Web.Tests;

public sealed class FoundryChatClientTests
{
    [Fact]
    public async Task GetAnswerUsesManagedIdentityAndFoundryOpenAiChatCompletions()
    {
        var handler = new RecordingHandler(
            """{"choices":[{"message":{"content":"  Try a C major shape.  "}}]}""");
        var credential = new RecordingCredential();
        using var httpClient = new HttpClient(handler);
        var service = new FoundryChatClient(httpClient, credential, CreateConfiguration());

        var answer = await service.GetAnswerAsync("How do I play C?", CancellationToken.None);

        Assert.Equal("Try a C major shape.", answer);
        Assert.Equal(
            "https://example.services.ai.azure.com/openai/v1/chat/completions",
            handler.RequestUri?.AbsoluteUri);
        Assert.Equal("Bearer test-token", handler.Authorization);
        Assert.Equal("https://ai.azure.com/.default", credential.Scope);

        using var body = JsonDocument.Parse(handler.RequestBody!);
        Assert.Equal("chat", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("system", body.RootElement.GetProperty("messages")[0].GetProperty("role").GetString());
        Assert.Equal("user", body.RootElement.GetProperty("messages")[1].GetProperty("role").GetString());
        Assert.Equal("How do I play C?", body.RootElement.GetProperty("messages")[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task GetAnswerReportsFoundryHttpErrors()
    {
        var handler = new RecordingHandler("{}", HttpStatusCode.TooManyRequests);
        using var httpClient = new HttpClient(handler);
        var service = new FoundryChatClient(httpClient, new RecordingCredential(), CreateConfiguration());

        var exception = await Assert.ThrowsAsync<FoundryRequestException>(
            () => service.GetAnswerAsync("Question", CancellationToken.None));

        Assert.Equal((int)HttpStatusCode.TooManyRequests, exception.StatusCode);
    }

    [Fact]
    public async Task GetAnswerRejectsMalformedFoundryResponses()
    {
        var handler = new RecordingHandler("""{"choices":[{"message":{}}]}""");
        using var httpClient = new HttpClient(handler);
        var service = new FoundryChatClient(httpClient, new RecordingCredential(), CreateConfiguration());

        await Assert.ThrowsAsync<InvalidDataException>(
            () => service.GetAnswerAsync("Question", CancellationToken.None));
    }

    private static IConfiguration CreateConfiguration() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AZURE_AI_FOUNDRY_ENDPOINT"] = "https://example.services.ai.azure.com/",
                ["AZURE_AI_FOUNDRY_DEPLOYMENT"] = "chat"
            })
            .Build();

    private sealed class RecordingCredential : TokenCredential
    {
        public string? Scope { get; private set; }

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Scope = requestContext.Scopes[0];
            return new AccessToken("test-token", DateTimeOffset.UtcNow.AddMinutes(5));
        }

        public override ValueTask<AccessToken> GetTokenAsync(
            TokenRequestContext requestContext,
            CancellationToken cancellationToken)
        {
            Scope = requestContext.Scopes[0];
            return ValueTask.FromResult(new AccessToken("test-token", DateTimeOffset.UtcNow.AddMinutes(5)));
        }
    }

    private sealed class RecordingHandler(string responseBody, HttpStatusCode statusCode = HttpStatusCode.OK)
        : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }
        public string? Authorization { get; private set; }
        public string? RequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            Authorization = request.Headers.Authorization?.ToString();
            RequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);

            return new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            };
        }
    }
}
