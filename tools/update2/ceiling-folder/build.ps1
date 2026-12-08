param(
    [Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$Year,
    [string]$BaselineConfig='tools/update2/ceiling-folder/baseline.json',
    [string]$OutputRoot='ceiling-folder-kit'
)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '../../..')
$config=Get-Content $BaselineConfig -Raw | ConvertFrom-Json
$v=(Get-Content VERSION.txt -Raw).Trim()
if($v -ne $config.next -or $env:GITHUB_REPOSITORY -cne $config.repository){throw 'Wrong target'}
if((Get-Content src/Loader/VERSION.txt -Raw).Trim() -ne $config.loaderVersion){throw 'Loader version changed'}

$workRoot="ceiling-folder-work-$($config.version)"
if(Test-Path $workRoot){Remove-Item $workRoot -Recurse -Force}
New-Item -ItemType Directory -Force $workRoot | Out-Null
$artifactZip=Join-Path $workRoot 'baseline-artifact.zip'
$inputRoot=Join-Path $workRoot 'input'
$baselineDir=Join-Path $workRoot 'baseline'
$outputDir=Join-Path $workRoot 'output'

$run=gh api "repos/$($config.repository)/actions/runs/$($config.run)"
if($LASTEXITCODE -ne 0){throw 'Baseline CI unavailable'}
$r=$run | ConvertFrom-Json
if($r.head_sha -cne $config.commit -or $r.status -ne 'completed' -or $r.conclusion -ne 'success'){throw 'Baseline run mismatch'}
$pin=$config.artifacts.PSObject.Properties[$Year].Value
$artifact=gh api "repos/$($config.repository)/actions/artifacts/$($pin.id)"
if($LASTEXITCODE -ne 0){throw 'Baseline artifact unavailable'}
$a=$artifact | ConvertFrom-Json
if($a.expired -or $a.digest -cne $pin.digest -or $a.workflow_run.id -ne $config.run -or $a.name -cne "PBCord-Update21-Folder-Revit$Year"){throw 'Baseline artifact mismatch'}
$endpoint="repos/$($config.repository)/actions/artifacts/$($pin.id)/zip"
cmd.exe /d /c "gh api $endpoint > `"$artifactZip`""
if($LASTEXITCODE -ne 0){throw 'Baseline download failed'}
if(("sha256:"+((Get-FileHash $artifactZip -Algorithm SHA256).Hash.ToLowerInvariant())) -cne $pin.digest){throw 'Baseline artifact SHA256 mismatch'}
Expand-Archive -LiteralPath $artifactZip -DestinationPath $inputRoot

$core="update2-output/initial-$Year/version/PBCord.dll"
python tools/update2/ceiling-folder/pack.py --year $Year --core $core --baseline-config $BaselineConfig --work-root $workRoot
if($LASTEXITCODE -ne 0){throw 'Baseline or package verification failed'}
dotnet run --project tools/update2/live-alpha/Verify/Verify.csproj -c Release -- $baselineDir $outputDir PBCord $Year $config.version $v bootstrap/PBCord.Bootstrap.dll version/PBCord.Loader.dll version/PBCord.dll PBCord.addin $env:GITHUB_SHA
if($LASTEXITCODE -ne 0){throw 'Hot metadata and rollback checks failed'}

if(Test-Path $OutputRoot){Remove-Item $OutputRoot -Recurse -Force}
$root=Join-Path $OutputRoot "PBCord/Alpha/Revit$Year"
$versionDir=Join-Path $root $v
New-Item -ItemType Directory -Force $versionDir | Out-Null
$stem="PBCord-v$v-Revit$Year"
Copy-Item (Join-Path $outputDir "$stem.zip") $versionDir
Copy-Item (Join-Path $outputDir "$stem-release.txt") $versionDir
Copy-Item (Join-Path $outputDir "$stem-release.txt") (Join-Path $root "latest.txt")
@(
    "Alpha acceptance only; not Stable.",
    "Source=$env:GITHUB_SHA; Baseline=$($config.commit); Revit=$Year; Version=$v",
    "Use Folder source and select the extracted kit root. Requires exact Update 2.1 $($config.version) Alpha seed. No live Revit execution."
) | Set-Content (Join-Path $OutputRoot 'REPORT.txt') -Encoding ascii
