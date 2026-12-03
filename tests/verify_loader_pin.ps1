param([Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$RevitVersion)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$loader="src/Loader/bin/Release/$RevitVersion/PBCord.Loader.dll"
$before=(Get-FileHash $loader -Algorithm SHA256).Hash
dotnet build src/Loader/PBCord.Loader.csproj -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' '-p:PluginVersion=99.99.99' --no-incremental
if($LASTEXITCODE -ne 0){throw 'Pinned loader rebuild failed'}
$after=(Get-FileHash $loader -Algorithm SHA256).Hash
if($before -ne $after){throw 'Core version changes the loader binary; full install would be required'}
Write-Host "PASS: unchanged loader SHA256 after core-version-only rebuild ($RevitVersion)"
