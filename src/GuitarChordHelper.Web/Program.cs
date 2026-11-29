using Azure.Core;
using Azure.Identity;
using GuitarChordHelper.Web;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<TokenCredential>(_ => new DefaultAzureCredential());
builder.Services.AddHttpClient<IChatCompletionClient, FoundryChatClient>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();

app.MapGet("/health", () => Results.Ok(new { status = "ok" }));
app.MapPost("/api/ask", async (
    AskRequest? request,
    IChatCompletionClient foundry,
    ILogger<Program> logger,
    CancellationToken cancellationToken) =>
{
    var validationError = PromptValidator.Validate(request?.Prompt);
    if (validationError is not null)
    {
        return Results.BadRequest(new { error = validationError });
    }

    try
    {
        var answer = await foundry.GetAnswerAsync(request!.Prompt!.Trim(), cancellationToken);
        return Results.Ok(new AskResponse(answer));
    }
    catch (FoundryRequestException exception)
    {
        logger.LogError(exception, "Azure AI Foundry returned HTTP {StatusCode}", exception.StatusCode);
        return Results.Problem(
            title: "AI service request failed",
            detail: "The AI service could not complete the request.",
            statusCode: StatusCodes.Status502BadGateway);
    }
    catch (HttpRequestException exception)
    {
        logger.LogError(exception, "Azure AI Foundry request failed");
        return Results.Problem(
            title: "AI service request failed",
            detail: "The AI service could not complete the request.",
            statusCode: StatusCodes.Status502BadGateway);
    }
    catch (AuthenticationFailedException exception)
    {
        logger.LogError(exception, "Managed identity authentication for Azure AI Foundry failed");
        return Results.Problem(
            title: "AI service authentication failed",
            detail: "The application could not authenticate with the AI service.",
            statusCode: StatusCodes.Status502BadGateway);
    }
    catch (InvalidDataException exception)
    {
        logger.LogError(exception, "Azure AI Foundry returned an invalid response");
        return Results.Problem(
            title: "AI service response was invalid",
            detail: "The AI service returned an invalid response.",
            statusCode: StatusCodes.Status502BadGateway);
    }
});
app.MapFallbackToFile("index.html");

app.Run();

public sealed record AskRequest(string? Prompt);

public sealed record AskResponse(string Answer);

public partial class Program { }
