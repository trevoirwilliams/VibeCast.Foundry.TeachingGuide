#Requires -Version 7.2
# Run from the solution root after dotnet tool restore and a Release build.
# Uses a disposable PostgreSQL database. No Azure sign-in or resources.
[CmdletBinding()]
param([string]$Image = 'postgres:18.3')
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$OutputEncoding = [Text.UTF8Encoding]::new($false)
$root = (Resolve-Path "$PSScriptRoot/..").Path
if ((Get-Location).Path -ne $root) { throw 'Run from the solution root.' }
$previous = $env:ConnectionStrings__vibecast
$priorPassword = $env:POSTGRES_PASSWORD
$id = $null
$role = 'id-vc-aaaaaaaaaaaaa'
$objectId = '11111111-1111-4111-8111-111111111111'

function Invoke-FixtureSql {
    param([string]$Db, [string]$Sql, [string]$Oid = $objectId)
    $Sql | docker exec -i $id psql -X -v ON_ERROR_STOP=1 `
        -v "runtime=$role" -v "principal=$Oid" -U postgres -d $Db -q
    if ($LASTEXITCODE) { throw "SQL check failed in $Db." }
}

try {
    $env:ConnectionStrings__vibecast =
        'Host=localhost;Database=vibecast;Username=postgres'
    $null = New-Item -Type Directory -Force artifacts
    dotnet ef migrations script --idempotent --no-build `
        --configuration Release --project src/VibeCast.Infrastructure `
        --startup-project src/VibeCast.Web --output artifacts/schema.sql
    if ($LASTEXITCODE) { throw 'Could not generate the schema.' }

    $env:POSTGRES_PASSWORD = [guid]::NewGuid().ToString('N')
    $id = docker run --rm --network none -d --env POSTGRES_PASSWORD `
        --label vibecast.test=release $Image
    if ($LASTEXITCODE -or $id -notmatch '^[a-f0-9]{64}$') {
        $id = $null
        throw 'Could not start the local PostgreSQL container.'
    }

    # Wait for the final server. The entrypoint first uses a temporary one.
    for ($i = 0; $i -lt 60; $i++) {
        docker exec $id pg_isready -q -h 127.0.0.1 -U postgres
        if (!$LASTEXITCODE) { break }
        Start-Sleep -Seconds 1
    }
    if ($i -eq 60) { throw 'PostgreSQL startup timed out.' }

    Invoke-FixtureSql postgres 'CREATE DATABASE vibecast;'
    Invoke-FixtureSql postgres (Get-Content scripts/local-identity-fixture.sql -Raw)
    $mapping = (Get-Content infra/map-identity.sql -Raw).Replace(
        'pg_catalog.pgaadauth_', 'fixture.pgaadauth_')
    Invoke-FixtureSql postgres $mapping
    Invoke-FixtureSql postgres $mapping
    $other = '22222222-2222-4222-8222-222222222222'
    $message = $mapping | docker exec -i $id psql -X -v ON_ERROR_STOP=1 `
        -v "runtime=$role" -v "principal=$other" -U postgres -d postgres -q 2>&1
    if (!$LASTEXITCODE -or "$message" -notmatch 'identity do not match') {
        throw 'Expected a role mapping conflict.'
    }

    Invoke-FixtureSql vibecast 'CREATE TABLE public.unrelated(id int);'
    foreach ($pass in 1, 2) {
        foreach ($file in 'artifacts/schema.sql',
                          'infra/seed-production-reference-data.sql',
                          'infra/grant-production-runtime.sql') {
            Invoke-FixtureSql vibecast (Get-Content $file -Raw)
        }
        if ($pass -eq 1) {
            Invoke-FixtureSql vibecast `
                'UPDATE "EpisodeFormatPolicies" SET "Rationale" = ''preserve administrator edit'';'
        }
    }
    Invoke-FixtureSql vibecast (Get-Content scripts/verify-local-production-database.sql -Raw)
    Write-Host 'Passed two schema runs, identity fixture, seed and runtime grants.'
}
finally {
    $env:ConnectionStrings__vibecast = $previous
    $env:POSTGRES_PASSWORD = $priorPassword
    if ($id) {
        docker stop --timeout 15 $id | Out-Null
        if ($LASTEXITCODE) { throw "Check disposable container $id." }
    }
}
