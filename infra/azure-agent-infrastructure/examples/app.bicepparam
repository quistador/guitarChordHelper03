using '../app.bicep'

param appName = 'guitar-chords'
param containerImage = 'bardsbeachhead01.azurecr.io/guitar-chords:v1'
param location = 'westus2'
param containerAppsEnvironmentName = 'guitar-chords-container-env01'
param foundryAccountName = 'guitar-chord-foundry01'
param foundryDeploymentName = 'chat'
param logAnalyticsWorkspaceName = 'guitar-chords-logs01'
param containerRegistryName = 'bardsbeachhead01'
param targetPort = 8080
