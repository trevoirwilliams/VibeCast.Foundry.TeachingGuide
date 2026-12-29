#Requires -Version 7.2
# Offline checks from the solution folder. Use the standalone Bicep CLI.
[CmdletBinding()]
param([string]$Bicep = 'bicep')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

function Read-Template([string]$Target, [string]$Action = 'build') {
    $obj = & $Bicep $Action $Target --no-restore --stdout
    if ($LASTEXITCODE) { throw "Could not compile $Target." }
    $obj | ConvertFrom-Json -Depth 100 -AsHashtable
}

function Assert-Plan([bool]$Ok, [string]$Detail) {
    if (!$Ok) { throw $Detail }
}

$prior = @($env:VIBECAST_LABEL,$env:VIBECAST_REGION,
    $env:VIBECAST_ADMIN_ID,$env:VIBECAST_ADMIN_UPN)
try {
    $env:VIBECAST_LABEL = 'demo42'
    $env:VIBECAST_REGION = 'eastus'
    $env:VIBECAST_ADMIN_ID = '11111111-1111-4111-8111-111111111111'
    $env:VIBECAST_ADMIN_UPN = 'operator@example.test'
    $linked = Read-Template infra/main.prod.bicepparam build-params
    $base = $linked.templateJson | ConvertFrom-Json -Depth 100 -AsHashtable
    $inputs = $linked.parametersJson | ConvertFrom-Json -AsHashtable
    Assert-Plan ($inputs.parameters.label.value -eq 'demo42') 'Linked parameter mismatch'
    Assert-Plan ($base.resources.Count -eq 8) 'Expected one group and seven modules'
    Assert-Plan (!($base.outputs.Keys -match 'password|secret|connectionstring|token')) 'Review outputs'

    $app = Read-Template infra/container-app.bicep
    $resource = $app.resources[0]
    $configuration = $resource.properties.configuration
    $container = $resource.properties.template.containers[0]
    $ingress = $configuration.ingress
    Assert-Plan ($ingress.targetPort -eq 8080 -and !$ingress.allowInsecure) 'Check ingress'
    Assert-Plan ($ingress.ipSecurityRestrictions.Count -eq 1 -and
        $ingress.ipSecurityRestrictions[0].action -eq 'Allow' -and
        $ingress.ipSecurityRestrictions[0].ipAddressRange -match '/32') 'Check operator access'
    Assert-Plan ($resource.identity.type -eq 'UserAssigned' -and
        $configuration.registries[0].identity -match 'identityId') 'Check pull identity'
    Assert-Plan ($app.variables.image -match '@' -and
        $app.variables.image -match 'digest') 'Expected an image pinned by digest'
    Assert-Plan (!$app.parameters.onboard.defaultValue) 'Registration must start closed'
    Assert-Plan (!($container.env.name -match 'ApiKey|CLIENT_SECRET')) 'Do not inject service keys'
    Assert-Plan ('KnowledgeStorage__SourcePathField' -in $container.env.name) 'Missing source field'
    $monitor = $container.env | Where-Object name -eq APPLICATIONINSIGHTS_CONNECTION_STRING
    Assert-Plan ($monitor.secretRef -eq 'insights') 'Check the monitor secret reference'
    foreach ($probe in $container.probes) {
        $path = if ($probe.type -eq 'Readiness') { '/health' } else { '/alive' }
        Assert-Plan ($probe.httpGet.path -eq $path -and $probe.httpGet.port -eq 8080) 'Probe mismatch'
    }
    Assert-Plan ($container.probes.Count -eq 3) 'Expected three probes'
    Write-Host 'Compiled the linked template and application. Offline configuration checks passed.'
}
finally {
    $env:VIBECAST_LABEL,$env:VIBECAST_REGION,
        $env:VIBECAST_ADMIN_ID,$env:VIBECAST_ADMIN_UPN = $prior
}
