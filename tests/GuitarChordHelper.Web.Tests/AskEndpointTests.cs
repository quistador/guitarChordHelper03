using System.Net;
using System.Net.Http.Json;
using GuitarChordHelper.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace GuitarChordHelper.Web.Tests;

public sealed class AskEndpointTests
{
    [Fact]
    public async Task AskReturnsAnswerForValidPrompt()
    {
        using var factory = new TestAppFactory();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/ask", new AskRequest("  How do I play C?  "));
        var result = await response.Content.ReadFromJsonAsync<AskResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Try a C major shape.", result?.Answer);
        Assert.Equal("How do I play C?", factory.ChatClient.LastPrompt);
    }

    [Fact]
    public async Task AskRejectsEmptyPromptWithoutCallingAiService()
    {
        using var factory = new TestAppFactory();
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/ask", new AskRequest(" \t "));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(factory.ChatClient.LastPrompt);
    }

    [Fact]
    public async Task AskReturnsBadGatewayWhenAiServiceFails()
    {
        using var factory = new TestAppFactory(throwRequestError: true);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/ask", new AskRequest("C major?"));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }

    private sealed class TestAppFactory(bool throwRequestError = false) : WebApplicationFactory<Program>
    {
        public FakeChatCompletionClient ChatClient { get; } = new(throwRequestError);

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IChatCompletionClient>();
                services.AddSingleton<IChatCompletionClient>(ChatClient);
            });
        }
    }

    private sealed class FakeChatCompletionClient(bool throwRequestError) : IChatCompletionClient
    {
        public string? LastPrompt { get; private set; }

        public Task<string> GetAnswerAsync(string prompt, CancellationToken cancellationToken)
        {
            LastPrompt = prompt;
            if (throwRequestError)
            {
                throw new FoundryRequestException((int)HttpStatusCode.TooManyRequests);
            }

            return Task.FromResult("Try a C major shape.");
        }
    }
}
