using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Core;

namespace GuitarChordHelper.Web;

public interface IChatCompletionClient
{
    Task<string> GetAnswerAsync(string prompt, CancellationToken cancellationToken);
}

public sealed class FoundryChatClient : IChatCompletionClient
{
    private const string FoundryScope = "https://ai.azure.com/.default";
    private readonly HttpClient _httpClient;
    private readonly TokenCredential _credential;
    private readonly Uri _endpoint;
    private readonly string _deployment;

    public FoundryChatClient(HttpClient httpClient, TokenCredential credential, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _credential = credential;

        var endpoint = configuration["AZURE_AI_FOUNDRY_ENDPOINT"];
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var endpointUri) ||
            endpointUri.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("AZURE_AI_FOUNDRY_ENDPOINT must be an absolute HTTPS URL.");
        }

        _endpoint = new Uri(endpointUri.AbsoluteUri.TrimEnd('/') + "/", UriKind.Absolute);
        _deployment = configuration["AZURE_AI_FOUNDRY_DEPLOYMENT"]?.Trim()
            ?? throw new InvalidOperationException("AZURE_AI_FOUNDRY_DEPLOYMENT is not configured.");
        if (string.IsNullOrWhiteSpace(_deployment))
        {
            throw new InvalidOperationException("AZURE_AI_FOUNDRY_DEPLOYMENT is not configured.");
        }
    }

    public async Task<string> GetAnswerAsync(string prompt, CancellationToken cancellationToken)
    {
        var token = await _credential.GetTokenAsync(
            new TokenRequestContext([FoundryScope]),
            cancellationToken);

        var requestUri = new Uri(
            _endpoint,
            "openai/v1/chat/completions");
        using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
        request.Content = JsonContent.Create(new
        {
            model = _deployment,
            messages = new[]
            {
                new
                {
                    role = "system",
                    content = "You are Guitar Chord Helper. Give clear, practical guidance about guitar chords, chord shapes, and progressions."
                },
                new { role = "user", content = prompt }
            }
        });

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new FoundryRequestException((int)response.StatusCode);
        }

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        JsonDocument document;
        try
        {
            document = await JsonDocument.ParseAsync(
                responseStream,
                cancellationToken: cancellationToken);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("Azure AI Foundry returned invalid JSON.", exception);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("choices", out var choices) ||
                choices.ValueKind != JsonValueKind.Array ||
                choices.GetArrayLength() == 0)
            {
                throw new InvalidDataException("Azure AI Foundry returned no completion choices.");
            }

            var choice = choices[0];
            if (choice.ValueKind != JsonValueKind.Object ||
                !choice.TryGetProperty("message", out var message) ||
                message.ValueKind != JsonValueKind.Object ||
                !message.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.String)
            {
                throw new InvalidDataException("Azure AI Foundry returned an invalid completion.");
            }

            var answer = content.GetString();
            if (string.IsNullOrWhiteSpace(answer))
            {
                throw new InvalidDataException("Azure AI Foundry returned an empty completion.");
            }

            return answer.Trim();
        }
    }
}

public sealed class FoundryRequestException(int statusCode)
    : Exception($"Azure AI Foundry returned HTTP {statusCode}.")
{
    public int StatusCode { get; } = statusCode;
}
