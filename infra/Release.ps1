#Requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('Preview','Provision','Outputs','PlanGrants','Grant',
        'Database','Publish','PreviewApp','DeployApp','RemoveExternalGrants')]
    [string]$Step,
    [string]$SettingsFile = "$PSScriptRoot/release.local.psd1",
    [string]$SchemaHash,
    [string]$Digest,
    [switch]$Onboard
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
. "$PSScriptRoot/Get-Release.ps1"
. "$PSScriptRoot/Set-ReleaseGrants.ps1"
. "$PSScriptRoot/Initialize-Database.ps1"

$settings = Read-ReleaseSettings $SettingsFile
$me = Get-ReleaseContext
$group = "rg-vibecast-$($settings.Label)"
$deployment = "vc-$($settings.Label)"
if ($Onboard -and $Step -notin 'PreviewApp','DeployApp') {
    throw 'Use -Onboard only with the application template.'
}

if ($Step -in 'Preview','Provision') {
    $exists = Invoke-ReleaseAz @('group','exists','-n',$group,'-o','tsv')
    if ($exists -ne 'false') { throw 'This release needs a new resource group.' }
    $env:VIBECAST_LABEL = $settings.Label
    $env:VIBECAST_REGION = $settings.Region
    $env:VIBECAST_ADMIN_ID = $me.id
    $env:VIBECAST_ADMIN_UPN = $me.userPrincipalName
    $action = if ($Step -eq 'Preview') { 'what-if' } else { 'create' }
    $cmd = @('deployment','sub',$action,'--name',$deployment,
        '--location',$settings.Region,'--parameters',
        "$PSScriptRoot/main.prod.bicepparam")
    if ($Step -eq 'Provision') {
        $cmd += @('--query','properties.provisioningState','-o','tsv')
    }
    Invoke-ReleaseAz $cmd
    return
}

$v = Get-ReleaseOutputs
switch ($Step) {
    'Outputs' { $v }
    'PlanGrants' { Get-ReleaseGrants }
    'Grant' { Set-ReleaseGrants }
    'RemoveExternalGrants' { Set-ReleaseGrants -RemoveExternal }
    'Database' { Initialize-ReleaseDatabase }
    'Publish' {
        $sha = git rev-parse HEAD
        if ($LASTEXITCODE -or $sha -cnotmatch '^[0-9a-f]{40}$') {
            throw 'Run from a checkout of the tested commit.'
        }
        $local = "vibecast-web:$sha"
        $info = docker image inspect $local | ConvertFrom-Json
        if ($LASTEXITCODE -or $info.Os -ne 'linux' -or $info.Architecture -ne 'amd64' -or
            $info.Config.Labels.'org.opencontainers.image.revision' -ne $sha -or
            $info.Config.User -notmatch '^[1-9][0-9]*$') {
            throw 'Build and inspect the release image first.'
        }
        $tag = "vibecast-web:$sha-$([guid]::NewGuid().ToString('N').Substring(0,8))"
        $remote = "$($v.loginServer)/$tag"
        Invoke-ReleaseAz @('acr','login','--name',$v.registryName,'-o','none') | Out-Host
        docker tag $info.Id $remote | Out-Host
        if ($LASTEXITCODE) { throw 'Tagging failed.' }
        docker push $remote | Out-Host
        if ($LASTEXITCODE) { throw 'Confirm the registry state before retrying.' }
        $stored = Invoke-ReleaseAz @('acr','repository','show','--name',$v.registryName,
            '--image',$tag,'--query','digest','-o','tsv')
        if ($stored -cnotmatch '^sha256:[a-f0-9]{64}$') {
            throw 'Could not verify the registry digest.'
        }
        Write-Host "Published $remote"
        $stored
    }
    { $_ -in 'PreviewApp','DeployApp' } {
        $parameters = Get-AppParameters
        $actual = Invoke-ReleaseAz @('acr','repository','show','--name',$v.registryName,
            '--image',"vibecast-web@$Digest",'--query','digest','-o','tsv')
        if ($actual -cne $Digest) { throw 'Registry digest mismatch.' }
        $action = if ($Step -eq 'PreviewApp') { 'what-if' } else { 'create' }
        $cmd = @('deployment','group',$action,'--name',"$deployment-app",
            '--resource-group',$group,'--template-file',"$PSScriptRoot/container-app.bicep",
            '--parameters')
        foreach ($item in $parameters.GetEnumerator()) {
            $cmd += "$($item.Key)=$($item.Value)"
        }
        if ($Step -eq 'PreviewApp') {
            $cmd += @('--result-format','ResourceIdOnly')
        }
        else {
            $cmd += @('--query','properties.outputs.ingressFqdn.value','-o','tsv')
        }
        Invoke-ReleaseAz $cmd
    }
}
