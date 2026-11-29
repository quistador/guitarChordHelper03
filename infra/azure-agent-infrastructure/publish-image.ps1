[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^[a-z0-9]{5,50}$')]
    [string] $RegistryName,

    [Parameter(Mandatory)]
    [ValidatePattern('^[a-z0-9]+(?:[._-][a-z0-9]+)*$')]
    [string] $ImageName,

    [Parameter(Mandatory)]
    [ValidatePattern('^[A-Za-z0-9_][A-Za-z0-9_.-]{0,127}$')]
    [string] $Tag,

    [string] $ContextPath = '.',

    [string] $Dockerfile = 'Dockerfile'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$context = Resolve-Path -LiteralPath $ContextPath
if (-not $context -or -not (Test-Path -LiteralPath $context.Path -PathType Container)) {
    throw "Docker build context is not a directory: $ContextPath"
}

$dockerfilePath = if ([System.IO.Path]::IsPathRooted($Dockerfile)) {
    $Dockerfile
} else {
    Join-Path $context.Path $Dockerfile
}
if (-not (Test-Path -LiteralPath $dockerfilePath -PathType Leaf)) {
    throw "Dockerfile was not found: $dockerfilePath"
}

$loginServer = & az acr show --name $RegistryName --query loginServer --output tsv
if ($LASTEXITCODE -ne 0) {
    throw "Unable to find Azure Container Registry '$RegistryName'. Check the name, subscription, and Azure CLI sign-in."
}
if ([string]::IsNullOrWhiteSpace(($loginServer -join ''))) {
    throw "Azure Container Registry '$RegistryName' returned no login server."
}
$loginServer = ($loginServer -join [Environment]::NewLine).Trim()
$imageReference = "${loginServer}/${ImageName}:${Tag}"

& az acr login --name $RegistryName
if ($LASTEXITCODE -ne 0) {
    throw "Azure Container Registry login failed for '$RegistryName'. Ensure your account has AcrPush access."
}

& docker build --platform linux/amd64 --file $dockerfilePath --tag $imageReference $context.Path
if ($LASTEXITCODE -ne 0) {
    throw "Docker image build failed for '$imageReference'."
}

& docker push $imageReference
if ($LASTEXITCODE -ne 0) {
    throw "Docker image push failed for '$imageReference'."
}

Write-Output $imageReference
