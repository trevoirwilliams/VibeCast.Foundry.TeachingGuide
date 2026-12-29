# A separate release step. The web application never uses these permissions.
function Initialize-ReleaseDatabase {
    $null = Get-Command psql -CommandType Application -ErrorAction Stop
    $schema = Join-Path $PSScriptRoot '../artifacts/schema.sql'
    if (!(Test-Path -LiteralPath $schema -PathType Leaf)) {
        throw 'Generate and review artifacts/schema.sql first.'
    }
    $hash = (Get-FileHash -LiteralPath $schema -Algorithm SHA256).Hash
    if (!$SchemaHash -or $SchemaHash -ne $hash) {
        throw 'The SQL file differs from the approved script.'
    }
    $server = @('--resource-group',$group,'--server-name',$v.serverName,
        '--name',"Operator-$([guid]::NewGuid().ToString('N'))")
    $rule = @('postgres','flexible-server','firewall-rule')
    $prior = @($env:PGPASSWORD,$env:PGSSLMODE,$env:PGSSLROOTCERT)
    $created = $false
    try {
        Write-Host "Temporary firewall rule $($server[-1])"
        Invoke-ReleaseAz ($rule + 'create' + $server +
            @('--start-ip-address',$settings.OperatorIp,
              '--end-ip-address',$settings.OperatorIp,'-o','none'))
        $created = $true
        $env:PGSSLMODE = 'verify-full'
        $env:PGSSLROOTCERT = 'system'
        $env:PGPASSWORD = Invoke-ReleaseAz @('account','get-access-token',
            '--resource-type','oss-rdbms','--query','accessToken','-o','tsv')
        if (!$env:PGPASSWORD) { throw 'Missing PostgreSQL access token.' }
        $argsCommon = @('-X','-w','-v','ON_ERROR_STOP=1','-h',$v.serverHost,
            '-U',$me.userPrincipalName,'-v',"runtime=$($v.identityName)",
            '-v',"principal=$($v.principalId)")
        # Allow time for a single-address firewall rule to take effect.
        for ($attempt = 0; $attempt -lt 12; $attempt++) {
            & psql @argsCommon -d postgres -c 'SELECT 1' | Out-Null
            if (!$LASTEXITCODE) { break }
            Start-Sleep -Seconds 5
        }
        if ($LASTEXITCODE) { throw 'Check DNS, TLS, the firewall and Entra administrator.' }
        & psql @argsCommon -d postgres -f "$PSScriptRoot/map-identity.sql"
        if ($LASTEXITCODE) { throw 'Could not map the Entra identity.' }
        foreach ($file in $schema, "$PSScriptRoot/seed-production-reference-data.sql",
            "$PSScriptRoot/grant-production-runtime.sql") {
            & psql @argsCommon -d vibecast -f $file
            if ($LASTEXITCODE) { throw "Review the failed step in $file." }
        }
    }
    finally {
        $env:PGPASSWORD, $env:PGSSLMODE, $env:PGSSLROOTCERT = $prior
        if ($created) {
            Invoke-ReleaseAz ($rule + 'delete' + $server + @('--yes','-o','none'))
        }
    }
}
