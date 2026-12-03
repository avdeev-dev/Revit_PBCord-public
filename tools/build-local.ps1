param(
    [ValidateSet('2024','2025','2026','2027','all')]
    [string]$RevitVersion = '2026'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$version = (Get-Content (Join-Path $root 'VERSION.txt') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
$years = if ($RevitVersion -eq 'all') { @('2024','2025','2026','2027') } else { @($RevitVersion) }
$runId = (Get-Date -Format 'yyyyMMdd-HHmmss') + '-' + [guid]::NewGuid().ToString('N').Substring(0,8)
$output = Join-Path (Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'PBCordBuilds') $runId
New-Item -ItemType Directory -Path $output -Force | Out-Null
Write-Host "Local output: $output"
foreach ($year in $years) {
    $destination = Join-Path $output "Revit$year"
    New-Item -ItemType Directory -Path $destination | Out-Null
    # Keep a transcript even if tests fail. Do not publish or install anything.
    Start-Transcript -Path (Join-Path $destination 'validation.log') | Out-Null
    try {
        & (Join-Path $PSScriptRoot 'validate-revit.ps1') -RevitVersion $year
        $source = Join-Path $root 'ci-output'
        foreach ($name in @("PBCord_v${version}_Revit${year}.zip",'SHA256.txt','BUILD_REPORT.txt')) {
            Copy-Item -LiteralPath (Join-Path $source $name) -Destination $destination
        }
        $zip = "PBCord_v${version}_Revit${year}.zip"
        $expected = ((Get-Content (Join-Path $destination 'SHA256.txt') -Raw).Trim() -split '\s+')[0]
        if ((Get-FileHash (Join-Path $destination $zip) -Algorithm SHA256).Hash -ne $expected) {
            throw 'Copied ZIP checksum mismatch'
        }
        Set-Content -Path (Join-Path $destination 'VALIDATION_PASS.txt') -Value "Automated checks passed for Revit $year. Real Revit tests not performed."
    } finally { Stop-Transcript | Out-Null }
}
Write-Host "PASS: requested local packages are in $output"
