# Guitar Chord Helper

An ASP.NET Core guitar chord helper with a prompt-and-response UI backed
by Azure AI Foundry. It exposes `/health` for a basic health check and listens on
HTTP port 8080, matching the Azure Container Apps configuration.

## Run locally

Install the .NET 10 SDK, then from the repository root run:

```powershell
$env:AZURE_AI_FOUNDRY_ENDPOINT = 'https://<your-foundry-account>.services.ai.azure.com/'
$env:AZURE_AI_FOUNDRY_DEPLOYMENT = 'chat'
dotnet run --project .\src\GuitarChordHelper.Web\GuitarChordHelper.Web.csproj --urls http://localhost:8080
```

The developer identity must be signed in and have the Cognitive Services User
role on the Foundry account. `DefaultAzureCredential` uses that
identity locally; the deployed Container App uses its managed identity. Open
<http://localhost:8080> for the app or <http://localhost:8080/health> for the
health response.

## Build and run as a container

From this directory:

```powershell
docker build -t guitar-chords-web:local .
docker run --rm -p 8080:8080 guitar-chords-web:local
```

Then open <http://localhost:8080>.

## Deploy to Azure Container Apps

Follow `infra\azure-agent-infrastructure\README.md` to build and publish the
image to ACR, deploy the app, and verify its public HTTPS URL. The app uses its
managed identity to reach the private Azure AI Foundry endpoint from the
Container Apps environment's VNet.
