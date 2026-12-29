targetScope = 'resourceGroup'

param location string = resourceGroup().location
param environmentId string
param identityId string
param clientId string
param loginServer string
@minLength(71)
@maxLength(71)
@description('Validated sha256 digest of the tested linux/amd64 image.')
param digest string
param operatorIp string
param serverHost string
param mediaUri string
param keyId string
param insightsName string
param foundryEndpoint string
param chatDeployment string
param imageDeployment string
param speechEndpoint string
param contentEndpoint string
param knowledgeUri string
param knowledgeContainer string
param searchEndpoint string
param knowledgeBase string
param knowledgeSource string
param sourcePathField string
param onboard bool = false

var database = 'Host=${serverHost};Port=5432;Database=vibecast;SSL Mode=VerifyFull'
var image = '${loginServer}/vibecast-web@${digest}'

resource insights 'Microsoft.Insights/components@2020-02-02' existing = {
  name: insightsName
}

resource app 'Microsoft.App/containerApps@2025-01-01' = {
  name: 'ca-vibecast'
  location: location
  identity: {
    type: 'UserAssigned'
    userAssignedIdentities: {
      '${identityId}': {}
    }
  }
  properties: {
    environmentId: environmentId
    workloadProfileName: 'Consumption'
    configuration: {
      activeRevisionsMode: 'Single'
      secrets: [
        {
          name: 'insights'
          value: insights.properties.ConnectionString
        }
      ]
      registries: [
        {
          server: loginServer
          identity: identityId
        }
      ]
      ingress: {
        external: true
        targetPort: 8080
        transport: 'auto'
        allowInsecure: false
        ipSecurityRestrictions: [
          {
            name: 'ReleaseOperator'
            action: 'Allow'
            ipAddressRange: '${operatorIp}/32'
          }
        ]
      }
    }
    template: {
      containers: [
        {
          name: 'vibecast-web'
          image: image
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ASPNETCORE_HTTP_PORTS', value: '8080' }
            { name: 'ASPNETCORE_FORWARDEDHEADERS_ENABLED', value: 'true' }
            { name: 'Registration__Enabled', value: string(onboard) }
            { name: 'Registration__AllowedEmail', value: onboard ? 'editor@example.test' : '' }
            { name: 'ConnectionStrings__vibecast', value: database }
            { name: 'AzureIdentity__ManagedIdentityClientId', value: clientId }
            { name: 'MediaStorage__ServiceUri', value: mediaUri }
            { name: 'DataProtection__BlobUri', value: '${mediaUri}vibecast-data-protection/keys.xml' }
            { name: 'DataProtection__KeyVaultKeyIdentifier', value: keyId }
            { name: 'DataProtection__ApplicationName', value: 'VibeCast-${resourceGroup().name}' }
            { name: 'KnowledgeStorage__ServiceUri', value: knowledgeUri }
            { name: 'KnowledgeStorage__ContainerName', value: knowledgeContainer }
            { name: 'KnowledgeStorage__SearchEndpoint', value: searchEndpoint }
            { name: 'KnowledgeStorage__KnowledgeBaseName', value: knowledgeBase }
            { name: 'KnowledgeStorage__KnowledgeSourceName', value: knowledgeSource }
            { name: 'KnowledgeStorage__SourcePathField', value: sourcePathField }
            { name: 'Foundry__ProjectEndpoint', value: foundryEndpoint }
            { name: 'Foundry__ChatModelDeployment', value: chatDeployment }
            { name: 'Foundry__ImageModelDeployment', value: imageDeployment }
            { name: 'Speech__Endpoint', value: speechEndpoint }
            { name: 'ContentUnderstanding__Endpoint', value: contentEndpoint }
            { name: 'APPLICATIONINSIGHTS_CONNECTION_STRING', secretRef: 'insights' }
          ]
          probes: [
            {
              type: 'Startup'
              httpGet: {
                path: '/alive'
                port: 8080
              }
              initialDelaySeconds: 2
              periodSeconds: 5
              timeoutSeconds: 3
              failureThreshold: 24
            }
            {
              type: 'Liveness'
              httpGet: {
                path: '/alive'
                port: 8080
              }
              initialDelaySeconds: 0
              periodSeconds: 10
              timeoutSeconds: 3
              failureThreshold: 3
            }
            {
              type: 'Readiness'
              httpGet: {
                path: '/health'
                port: 8080
              }
              initialDelaySeconds: 1
              periodSeconds: 10
              timeoutSeconds: 7
              failureThreshold: 12
            }
          ]
        }
      ]
      scale: {
        minReplicas: 1
        maxReplicas: 1
      }
    }
  }
}

output appId string = app.id
output ingressFqdn string = app.properties.configuration.ingress.fqdn
