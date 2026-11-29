targetScope = 'resourceGroup'

@description('Azure region for the shared resources.')
param location string = resourceGroup().location

@description('Name of the shared Log Analytics workspace.')
param logAnalyticsWorkspaceName string

@description('Name of the shared Azure Container Apps environment.')
param containerAppsEnvironmentName string

@description('Globally unique name of the shared Azure AI Foundry account.')
param foundryAccountName string

@description('Globally unique lowercase alphanumeric name of the Azure Container Registry used for app images.')
@minLength(5)
@maxLength(50)
param containerRegistryName string

@description('Name of the private virtual network for the shared services.')
param virtualNetworkName string = '${containerAppsEnvironmentName}-vnet'

@description('Address space for the private virtual network. Use a range that does not overlap connected networks.')
param virtualNetworkAddressPrefix string = '10.0.0.0/16'

@description('Address prefix for the dedicated Container Apps infrastructure subnet. Workload profiles require at least /27.')
param containerAppsSubnetAddressPrefix string = '10.0.0.0/23'

@description('Address prefix for the dedicated private endpoint subnet.')
param privateEndpointSubnetAddressPrefix string = '10.0.2.0/27'

@description('Name of the Azure AI Foundry private endpoint.')
param foundryPrivateEndpointName string = '${containerAppsEnvironmentName}-foundry-pe'

@description('Name of the model deployment exposed to the apps.')
param foundryDeploymentName string = 'chat'

@description('Azure AI Foundry model name.')
param foundryModelName string = 'gpt-oss-120b'

@description('Azure AI Foundry model version.')
param foundryModelVersion string = '1'

@description('Capacity for the model deployment.')
@minValue(1)
param foundryDeploymentCapacity int = 10

resource virtualNetwork 'Microsoft.Network/virtualNetworks@2023-09-01' = {
  name: virtualNetworkName
  location: location
  properties: {
    addressSpace: {
      addressPrefixes: [
        virtualNetworkAddressPrefix
      ]
    }
    // Keep subnet definitions on the VNet PUT so redeployments preserve subnets in use.
    subnets: [
      {
        name: 'container-apps'
        properties: {
          addressPrefix: containerAppsSubnetAddressPrefix
          delegations: [
            {
              name: 'Microsoft.App/environments'
              properties: {
                serviceName: 'Microsoft.App/environments'
              }
            }
          ]
        }
      }
      {
        name: 'private-endpoints'
        properties: {
          addressPrefix: privateEndpointSubnetAddressPrefix
          privateEndpointNetworkPolicies: 'Disabled'
        }
      }
    ]
  }
}

var containerAppsSubnetId = resourceId('Microsoft.Network/virtualNetworks/subnets', virtualNetwork.name, 'container-apps')
var privateEndpointSubnetId = resourceId('Microsoft.Network/virtualNetworks/subnets', virtualNetwork.name, 'private-endpoints')

resource logAnalyticsWorkspace 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: logAnalyticsWorkspaceName
  location: location
  properties: {
    retentionInDays: 30
    sku: {
      name: 'PerGB2018'
    }
  }
}

resource containerRegistry 'Microsoft.ContainerRegistry/registries@2023-07-01' = {
  name: containerRegistryName
  location: location
  sku: {
    name: 'Basic'
  }
  properties: {
    adminUserEnabled: false
    publicNetworkAccess: 'Enabled'
  }
}

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: containerAppsEnvironmentName
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalyticsWorkspace.properties.customerId
        sharedKey: logAnalyticsWorkspace.listKeys().primarySharedKey
      }
    }
    vnetConfiguration: {
      infrastructureSubnetId: containerAppsSubnetId
      internal: false
    }
    workloadProfiles: [
      {
        name: 'Consumption'
        workloadProfileType: 'Consumption'
      }
    ]
  }
}

resource foundryAccount 'Microsoft.CognitiveServices/accounts@2025-06-01' = {
  name: foundryAccountName
  location: location
  kind: 'AIServices'
  identity: {
    type: 'SystemAssigned'
  }
  sku: {
    name: 'S0'
  }
  properties: {
    allowProjectManagement: true
    customSubDomainName: foundryAccountName
    disableLocalAuth: true
    publicNetworkAccess: 'Disabled'
  }
}

resource foundryProject 'Microsoft.CognitiveServices/accounts/projects@2025-06-01' = {
  parent: foundryAccount
  name: 'guitar-chord-helper'
  location: location
  identity: {
    type: 'SystemAssigned'
  }
  properties: {
    displayName: 'Guitar Chord Helper'
    description: 'Foundry project for the Guitar Chord Helper application.'
  }
}

resource foundryPrivateDnsZone 'Microsoft.Network/privateDnsZones@2020-06-01' = {
  name: 'privatelink.services.ai.azure.com'
  location: 'global'
}

resource foundryPrivateDnsLink 'Microsoft.Network/privateDnsZones/virtualNetworkLinks@2020-06-01' = {
  parent: foundryPrivateDnsZone
  name: guid(foundryPrivateDnsZone.id, virtualNetwork.id)
  location: 'global'
  properties: {
    registrationEnabled: false
    virtualNetwork: {
      id: virtualNetwork.id
    }
  }
}

resource foundryPrivateEndpoint 'Microsoft.Network/privateEndpoints@2023-09-01' = {
  name: foundryPrivateEndpointName
  location: location
  properties: {
    subnet: {
      id: privateEndpointSubnetId
    }
    privateLinkServiceConnections: [
      {
        name: '${foundryPrivateEndpointName}-connection'
        properties: {
          privateLinkServiceId: foundryAccount.id
          groupIds: [
            'account'
          ]
        }
      }
    ]
  }
}

resource foundryPrivateDnsZoneGroup 'Microsoft.Network/privateEndpoints/privateDnsZoneGroups@2023-09-01' = {
  parent: foundryPrivateEndpoint
  name: 'default'
  properties: {
    privateDnsZoneConfigs: [
      {
        name: 'foundry'
        properties: {
          privateDnsZoneId: foundryPrivateDnsZone.id
        }
      }
    ]
  }
}

resource foundryDeployment 'Microsoft.CognitiveServices/accounts/deployments@2023-05-01' = {
  parent: foundryAccount
  name: foundryDeploymentName
  dependsOn: [
    foundryProject
  ]
  sku: {
    name: 'GlobalStandard'
    capacity: foundryDeploymentCapacity
  }
  properties: {
    model: {
      format: 'OpenAI-OSS'
      name: foundryModelName
      version: foundryModelVersion
    }
  }
}

output logAnalyticsWorkspaceName string = logAnalyticsWorkspace.name
output logAnalyticsWorkspaceResourceId string = logAnalyticsWorkspace.id
output containerRegistryName string = containerRegistry.name
output containerRegistryLoginServer string = containerRegistry.properties.loginServer
output virtualNetworkName string = virtualNetwork.name
output virtualNetworkResourceId string = virtualNetwork.id
output containerAppsEnvironmentName string = containerAppsEnvironment.name
output containerAppsEnvironmentResourceId string = containerAppsEnvironment.id
output containerAppsEnvironmentStaticIp string = containerAppsEnvironment.properties.staticIp
output foundryAccountName string = foundryAccount.name
output foundryAccountEndpoint string = 'https://${foundryAccount.name}.services.ai.azure.com/'
output foundryPrivateEndpointResourceId string = foundryPrivateEndpoint.id
output foundryDeploymentName string = foundryDeployment.name
