targetScope = 'subscription'

@minLength(3)
@maxLength(12)
param label string
param location string
param adminObjectId string
param adminUpn string

var suffix = uniqueString(subscription().id, hosting.name)
var tags = {
  application: 'VibeCast'
  purpose: 'vibecast-hosting'
  label: label
}

resource hosting 'Microsoft.Resources/resourceGroups@2024-03-01' = {
  name: 'rg-vibecast-${label}'
  location: location
  tags: tags
}

module identity './modules/identity.bicep' = {
  scope: hosting
  name: 'identity'
  params: {
    name: 'id-vc-${suffix}'
    location: location
    tags: tags
  }
}

module registry './modules/registry.bicep' = {
  scope: hosting
  name: 'registry'
  params: {
    name: 'acrvc${suffix}'
    location: location
    tags: tags
  }
}

module network './modules/network.bicep' = {
  scope: hosting
  name: 'network'
  params: {
    location: location
    tags: tags
  }
}

module postgres './modules/postgres.bicep' = {
  scope: hosting
  name: 'postgres'
  params: {
    serverName: 'pg-vc-${suffix}'
    location: location
    adminObjectId: adminObjectId
    adminUpn: adminUpn
    applicationIp: network.outputs.egressIp
    tags: tags
  }
}

module storage './modules/storage.bicep' = {
  scope: hosting
  name: 'media-and-keys'
  params: {
    name: 'stvc${suffix}'
    location: location
    tags: tags
  }
}

module vault './modules/key-vault.bicep' = {
  scope: hosting
  name: 'vault'
  params: {
    name: 'kv-vc-${suffix}'
    location: location
    tags: tags
  }
}

module monitor './modules/monitor.bicep' = {
  scope: hosting
  name: 'observability'
  params: {
    location: location
    tags: tags
  }
}

// Only resource identifiers and routing values leave this deployment.
output groupName string = hosting.name
output identityId string = identity.outputs.id
output identityName string = identity.outputs.name
output clientId string = identity.outputs.clientId
output principalId string = identity.outputs.principalId
output registryId string = registry.outputs.id
output registryName string = registry.outputs.name
output loginServer string = registry.outputs.loginServer
output serverName string = postgres.outputs.name
output serverHost string = postgres.outputs.host
output environmentId string = network.outputs.environmentId
output egressIp string = network.outputs.egressIp
output accountId string = storage.outputs.id
output mediaUri string = storage.outputs.serviceUri
output vaultId string = vault.outputs.id
output keyId string = vault.outputs.keyIdentifier
output insightsId string = monitor.outputs.id
output insightsName string = monitor.outputs.name
