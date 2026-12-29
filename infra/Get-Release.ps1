# Common functions for the public Azure release. No credentials are saved here.
function Invoke-ReleaseAz {
    param([Parameter(Mandatory)][string[]]$Command)
    $result = & az @Command --subscription $settings.Subscription --only-show-errors
    if ($LASTEXITCODE) {
        throw "Azure CLI failed at $($Command[0..1] -join ' '). Stop and inspect the error."
    }
    $result
}

function Read-ReleaseSettings {
    param([string]$File)
    $s = Import-PowerShellDataFile -LiteralPath $File
    foreach ($field in 'Subscription', 'Tenant') {
        if ([guid]$s[$field] -eq [guid]::Empty) {
            throw "Replace $field with a nonempty GUID."
        }
    }
    if ($s.Label -cnotmatch '^[a-z][a-z0-9]{2,11}$' -or
        $s.Region -cnotmatch '^[a-z][a-z0-9]{1,35}$' -or
        $s.KnowledgeAccount -cnotmatch '^[a-z0-9]{3,24}$' -or
        $s.KnowledgeContainer -cnotmatch '^[a-z0-9]+(-[a-z0-9]+)*$' -or
        $s.SourcePathField -ceq 'replace_with_verified_field' -or
        $s.SourcePathField -cnotmatch '^[A-Za-z][A-Za-z0-9_]*$') {
        throw 'Check the label, region, storage settings and indexed source path field.'
    }
    foreach ($field in 'ServicesGroup','SearchName','FoundryName','SpeechName',
        'ContentName','ChatDeployment','ImageDeployment','KnowledgeSource','KnowledgeBase') {
        if ($s[$field] -notmatch '^[a-zA-Z0-9][a-zA-Z0-9_.-]{0,127}$') {
            throw "Check the name in $field."
        }
    }
    if ($s.ServicesGroup -eq "rg-vibecast-$($s.Label)") {
        throw 'The shared AI resources must stay outside the disposable group.'
    }
    $ip = [ipaddress]$s.OperatorIp
    if ($ip.AddressFamily -ne 'InterNetwork' -or $ip.ToString() -ne $s.OperatorIp -or
        $s.OperatorIp -match '^(0\.|127\.|10\.|169\.254\.|192\.168\.|172\.(1[6-9]|2[0-9]|3[01])\.|192\.0\.2\.|198\.51\.100\.|203\.0\.113\.|22[4-9]\.|2[3-5][0-9]\.)') {
        throw 'Enter your individual public egress IPv4 address, without a CIDR suffix.'
    }
    foreach ($field in 'FoundryEndpoint','ContentEndpoint','SpeechEndpoint') {
        if ($s[$field] -cnotmatch '^https://[a-z0-9-]+\.(openai\.azure|cognitiveservices\.azure|services\.ai\.azure)\.com/$') {
            throw "Use a resource root ending in / for $field. Check its custom subdomain."
        }
    }
    return $s
}

function Get-ReleaseContext {
    $account = Invoke-ReleaseAz @('account','show','--output','json') | ConvertFrom-Json
    if ($account.id -ne $settings.Subscription -or $account.tenantId -ne $settings.Tenant -or
        $account.environmentName -ne 'AzureCloud' -or $account.state -ne 'Enabled') {
        throw 'Check the active account, cloud, tenant and subscription.'
    }
    $me = Invoke-ReleaseAz @('ad','signed-in-user','show','--output','json') | ConvertFrom-Json
    if ([guid]$me.id -eq [guid]::Empty -or !$me.userPrincipalName) {
        throw 'Use an interactive Microsoft Entra user for this release.'
    }
    return $me
}

function Get-ReleaseOutputs {
    $raw = Invoke-ReleaseAz @('deployment','sub','show','--name',$deployment,
        '--query','properties.outputs','--output','json') | ConvertFrom-Json -AsHashtable
    $v = @{}
    foreach ($k in 'groupName','identityId','identityName','clientId','principalId',
        'registryId','registryName','loginServer','serverName','serverHost','environmentId',
        'egressIp','accountId','mediaUri','vaultId','keyId','insightsId','insightsName') {
        if (!$raw[$k].value) { throw "Missing deployment output $k." }
        $v[$k] = [string]$raw[$k].value
    }
    $scope = "/subscriptions/$($settings.Subscription)/resourceGroups/$group/providers/"
    if ($v.groupName -ne $group -or $v.identityName -cnotmatch '^id-vc-[a-z0-9]{13}$' -or
        $v.identityId -ne "${scope}Microsoft.ManagedIdentity/userAssignedIdentities/$($v.identityName)" -or
        $v.serverHost -ne "$($v.serverName).postgres.database.azure.com" -or
        $v.serverName -cnotmatch '^pg-vc-[a-z0-9]{13}$' -or
        $v.loginServer -ne "$($v.registryName).azurecr.io" -or
        $v.registryName -cnotmatch '^acrvc[a-z0-9]{13}$' -or
        $v.mediaUri -cnotmatch '^https://stvc[a-z0-9]{13}\.blob\.core\.windows\.net/$' -or
        $v.keyId -cnotmatch '^https://kv-vc-[a-z0-9]{13}\.vault\.azure\.net/keys/data-protection$') {
        throw 'Deployment outputs do not match the release.'
    }
    foreach ($k in 'registryId','environmentId','accountId','vaultId','insightsId') {
        if (!$v[$k].StartsWith($scope, [StringComparison]::OrdinalIgnoreCase)) {
            throw "$k is outside the dedicated resource group."
        }
    }
    $identity = Invoke-ReleaseAz @('identity','show','-g',$group,'--name',$v.identityName,
        '--output','json') | ConvertFrom-Json
    if ($identity.clientId -ne $v.clientId -or $identity.principalId -ne $v.principalId) {
        throw 'The managed identity changed. Review the mapping and assignments.'
    }
    return $v
}

function Get-AppParameters {
    if ($Digest -cnotmatch '^sha256:[a-f0-9]{64}$') { throw 'Use the full image digest.' }
    return [ordered]@{
        environmentId = $v.environmentId
        identityId = $v.identityId
        clientId = $v.clientId
        loginServer = $v.loginServer
        digest = $Digest
        operatorIp = $settings.OperatorIp
        serverHost = $v.serverHost
        mediaUri = $v.mediaUri
        keyId = $v.keyId
        insightsName = $v.insightsName
        foundryEndpoint = $settings.FoundryEndpoint
        chatDeployment = $settings.ChatDeployment
        imageDeployment = $settings.ImageDeployment
        speechEndpoint = $settings.SpeechEndpoint
        contentEndpoint = $settings.ContentEndpoint
        knowledgeUri = "https://$($settings.KnowledgeAccount).blob.core.windows.net/"
        knowledgeContainer = $settings.KnowledgeContainer
        searchEndpoint = "https://$($settings.SearchName).search.windows.net/"
        knowledgeBase = $settings.KnowledgeBase
        knowledgeSource = $settings.KnowledgeSource
        sourcePathField = $settings.SourcePathField
        onboard = $Onboard.IsPresent.ToString().ToLowerInvariant()
    }
}
