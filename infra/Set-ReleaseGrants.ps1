function Get-ReleaseGrants {
    $common = "/subscriptions/$($settings.Subscription)/resourceGroups/$($settings.ServicesGroup)/providers"
    $ai = "$common/Microsoft.CognitiveServices/accounts"
    $kb = "$common/Microsoft.Storage/storageAccounts/$($settings.KnowledgeAccount)"
    $containers = "$($v.accountId)/blobServices/default/containers"
    $blobRole = 'Storage Blob Data Contributor'

    function New-Grant($Role, $Scope, $External = $false, $Operator = $false) {
        [pscustomobject]@{
            Role = $Role
            Scope = $Scope
            External = $External
            Id = if ($Operator) { $me.id } else { $v.principalId }
            Type = if ($Operator) { 'User' } else { 'ServicePrincipal' }
        }
    }

    New-Grant 'AcrPush' $v.registryId $false $true
    New-Grant 'AcrPull' $v.registryId
    New-Grant $blobRole "$containers/vibecast-media"
    New-Grant $blobRole "$containers/vibecast-data-protection"
    New-Grant 'Key Vault Crypto Service Encryption User' $v.vaultId
    New-Grant 'Monitoring Metrics Publisher' $v.insightsId

    $path = "$kb/blobServices/default/containers/$($settings.KnowledgeContainer)"
    New-Grant $blobRole $path $true
    $search = "$common/Microsoft.Search/searchServices/$($settings.SearchName)"
    New-Grant 'Search Index Data Reader' $search $true
    New-Grant 'Cognitive Services OpenAI User' "$ai/$($settings.FoundryName)" $true
    New-Grant 'Cognitive Services Speech User' "$ai/$($settings.SpeechName)" $true
    New-Grant 'Cognitive Services Content Understanding Reader' `
        "$ai/$($settings.ContentName)" $true
}

function Set-ReleaseGrants {
    param([switch]$RemoveExternal)
    foreach ($grant in Get-ReleaseGrants) {
        if ($RemoveExternal -and !$grant.External) { continue }
        $lookup = @('role','assignment','list','--scope',$grant.Scope,
            '--assignee-object-id',$grant.Id,'--role',$grant.Role,
            '--fill-principal-name','false','--output','json')
        $rows = Invoke-ReleaseAz $lookup | ConvertFrom-Json
        $exact = @($rows | Where-Object {
            $_ -and $_.scope -eq $grant.Scope -and
            $_.principalId -eq $grant.Id -and $_.roleDefinitionName -eq $grant.Role
        })

        if ($RemoveExternal) {
            foreach ($row in $exact) {
                if (!$row.id.StartsWith("$($grant.Scope)/providers/Microsoft.Authorization/roleAssignments/",
                        [StringComparison]::OrdinalIgnoreCase)) {
                    throw 'Unexpected role assignment ID.'
                }
                Invoke-ReleaseAz @('role','assignment','delete','--ids',$row.id,'-o','none')
            }
        }
        elseif (!$exact.Count) {
            Invoke-ReleaseAz @('role','assignment','create',
                '--assignee-object-id',$grant.Id,
                '--assignee-principal-type',$grant.Type,
                '--scope',$grant.Scope,'--role',$grant.Role,'--output','none')
        }
        Write-Host "$($grant.Type)  $($grant.Role)  $($grant.Scope)"
    }
}
