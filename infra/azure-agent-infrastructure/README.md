# Azure AI infrastructure

This deployment uses Azure Container Apps for a publicly reachable Guitar Chord Helper ASP.NET app, with Azure AI Foundry GPT-OSS reachable only through a private endpoint. The Bicep templates provision resources; Docker builds and publishes the application image.

The Foundry deployment uses GPT-OSS 120B with the Global Standard, pay-per-token SKU. The Azure resources are in `westus2`, but Global Standard inference may be processed in any Azure region. GPT-OSS 20B is only available through managed compute, so this avoids an always-on GPU deployment.

Set the resource group and subscription context used below:

```powershell
$subscriptionId = "315f8cb5-ea36-4898-854f-ea81a833abdf"
$resourceGroupName = "guitar-chord-rg03"
az account set --subscription $subscriptionId
az group create --name $resourceGroupName --location westus2
```

## Deploy shared resources

First, edit `examples\shared.bicepparam` and replace `containerRegistryName` with a globally unique name containing 5-50 lowercase letters and numbers. Use the same name for `containerRegistryName` in `examples\app.bicepparam`. Review the other shared resource names and private network CIDRs as well.

Deploy the shared resources, including Basic ACR:

```powershell
az deployment group create `
  --resource-group $resourceGroupName `
  --template-file infra/azure-agent-infrastructure/shared.bicep `
  --parameters infra/azure-agent-infrastructure/examples/shared.bicepparam
```

The registry has admin credentials disabled; anonymous pulls are disabled by default. ACR accepts Microsoft Entra authentication by default, including the ARM-scoped tokens required by Container Apps managed-identity pulls. Check with `az acr config authentication-as-arm show -r $acrName`; if disabled, enable it with `az acr config authentication-as-arm update -r $acrName --status enabled`. Its Basic SKU endpoint is public but requires RBAC; use Premium ACR and private endpoint/DNS if registry networking must also be private. The app ingress is public over HTTPS; the Foundry account and model endpoint remain private.

## Build and publish the ASP.NET app

The existing `src\GuitarChordHelper.Web\Dockerfile` is a multi-stage build: it uses the public .NET SDK image to publish this app, then copies the output into the ASP.NET runtime base image. The final image contains the app; `mcr.microsoft.com/dotnet/aspnet:10.0` by itself does not.

The recommended approach is to let Azure Container Registry build and publish the image. This sends the source directory to ACR and runs the Dockerfile there, so Docker Desktop, WSL, and a local Linux environment are not required. First sign in to the correct Azure subscription with `az login`. The signed-in user needs permission to push images to the registry (the `AcrPush` role). An administrator with role-assignment permission can grant it:

```powershell
$acrName = '<the-containerRegistryName-from-shared-parameters>'
$registryId = az acr show --name $acrName --query id --output tsv
$userObjectId = az ad signed-in-user show --query id --output tsv
az role assignment create `
  --assignee-object-id $userObjectId `
  --assignee-principal-type User `
  --scope $registryId `
  --role AcrPush
```

From the repository root, build and publish `guitar-chords:v1` remotely:

```powershell
$imageTag = 'v1'
az acr build `
  --registry $acrName `
  --resource-group $resourceGroupName `
  --image "guitar-chords:$imageTag" `
  --file .\src\GuitarChordHelper.Web\Dockerfile `
  .\src\GuitarChordHelper.Web
```

The source directory is the build context. Because Azure CLI resolves `--file` relative to the current working directory, the Dockerfile path is given from the repository root. A successful build pushes the resulting image to the registry. Its full image reference is:

```powershell
$loginServer = az acr show --name $acrName --query loginServer --output tsv
$image = "${loginServer}/guitar-chords:${imageTag}"
$image
```

For a local Docker build instead, install/start Docker Desktop (for example, `winget install --id Docker.DockerDesktop --exact`) and use the repository's helper:

```powershell
& .\infra\azure-agent-infrastructure\publish-image.ps1 `
  -RegistryName $acrName `
  -ImageName 'guitar-chords' `
  -Tag $imageTag `
  -ContextPath '.\src\GuitarChordHelper.Web'
```

The helper builds for Linux `amd64`, pushes the image, and prints its full image reference.

## Deploy the app

Set `containerImage` in `examples\app.bicepparam` to the image reference printed above, and ensure `containerRegistryName` matches the shared parameters. Deploy after the image has been pushed:

```powershell
az deployment group create `
  --resource-group $resourceGroupName `
  --template-file infra/azure-agent-infrastructure/app.bicep `
  --parameters infra/azure-agent-infrastructure/examples/app.bicepparam
```

The app deployment creates a user-assigned managed identity for ACR pulls and grants it `AcrPull`; the Container App uses it without storing registry credentials. Its system-assigned identity separately accesses Azure AI Foundry with the `Cognitive Services User` role. The deployment identity must have permission to create role assignments on the registry and Foundry account (for example, `Owner` or `User Access Administrator` plus `Contributor` on the resource group). Allow a few minutes for new role assignments to propagate.

The app ingress is public over HTTPS at the `appUrl` deployment output. Azure AI Foundry remains private; only the app's VNet-connected environment can resolve and access its private endpoint. The app listens on port 8080, matching the Dockerfile and `targetPort` parameter.
