#Requires -Version 7.2
# Build a tagged image from the committed tree. No registry login or push.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if ((Get-Location).Path -ne (Resolve-Path "$PSScriptRoot/..").Path) {
    throw 'Run from the solution root.'
}
$changes = git status --porcelain
if ($LASTEXITCODE -or $changes) { throw 'Use a clean checkout of the tested commit.' }
$sha = git rev-parse HEAD
if ($LASTEXITCODE -or $sha -cnotmatch '^[0-9a-f]{40}$') { throw 'Check the Git revision.' }
$dest = "artifacts/build-$([guid]::NewGuid().ToString('N'))"
$null = New-Item -ItemType Directory -Path $dest -Force
git archive --format=zip -o "$dest/source.zip" HEAD
if ($LASTEXITCODE) { throw 'Git archive failed.' }
Expand-Archive -LiteralPath "$dest/source.zip" -DestinationPath "$dest/src"
docker build --platform linux/amd64 --label "org.opencontainers.image.revision=$sha" `
    -t "vibecast-web:$sha" "$dest/src"
if ($LASTEXITCODE) { throw 'Image build failed.' }
$uid = docker image inspect "vibecast-web:$sha" --format '{{.Config.User}}'
if ($LASTEXITCODE -or $uid -notmatch '^[1-9][0-9]*$') { throw 'Expected a non-root image.' }
Write-Host "vibecast-web:$sha (UID $uid)"
