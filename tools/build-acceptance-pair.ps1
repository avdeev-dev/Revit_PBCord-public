param([Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$RevitVersion)
$ErrorActionPreference='Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$versionFile = Join-Path $root 'VERSION.txt'
$original = [IO.File]::ReadAllBytes($versionFile)
$version = [IO.File]::ReadAllText($versionFile).Trim()
$out = Join-Path $root 'acceptance'
if (Test-Path $out) { throw 'Acceptance output must be fresh' }
New-Item -ItemType Directory -Force "$out/candidate" | Out-Null
function Copy-Package([string]$v,[string]$kind) {
    $src = Join-Path $root 'ci-output'
    $name = ('PBCord_v{0}_Revit{1}.zip' -f $v,$RevitVersion)
    Copy-Item -LiteralPath (Join-Path $src $name) -Destination "$out/$kind"
    foreach ($file in @('SHA256.txt','BUILD_REPORT.txt')) {
        Copy-Item -LiteralPath (Join-Path $src $file) -Destination "$out/$kind"
    }
}
& "$root/tools/ci-build.ps1" -RevitVersion $RevitVersion -SimpleHotUpdate
Copy-Package $version 'candidate'
if ($version -ne '0.7.3') { return }
if ((Get-Content 'src/Loader/VERSION.txt' -Raw).Trim() -ne '0.7.2') { throw 'Unexpected pinned loader version' }
New-Item -ItemType Directory -Force "$out/baseline" | Out-Null
try {
    [IO.File]::WriteAllText($versionFile,"0.7.2" + [Environment]::NewLine,[Text.Encoding]::ASCII)
    & "$root/tools/ci-build.ps1" -RevitVersion $RevitVersion -SimpleHotUpdate
    Copy-Package '0.7.2' 'baseline'
    Add-Content "$out/baseline/BUILD_REPORT.txt" 'AcceptanceBaseline=true; same engineering source with baseline version; not an official channel artifact.'
} finally {
    [IO.File]::WriteAllBytes($versionFile,$original)
}
python -X utf8 "$root/tools/verify-acceptance-pair.py" 'PBCord' $RevitVersion '0.7.2' '0.7.3' $out
if ($LASTEXITCODE -ne 0) { throw 'Acceptance pair validation failed' }
