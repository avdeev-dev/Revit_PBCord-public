param([Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$Year)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '../../..')
$config=Get-Content tools/update2/ceiling-folder/baseline-0.7.17.json -Raw | ConvertFrom-Json
$v=(Get-Content VERSION.txt -Raw).Trim()
if($v -ne $config.next -or $env:GITHUB_REPOSITORY -cne $config.repository){throw 'Wrong target'}
if((Get-Content src/Loader/VERSION.txt -Raw).Trim() -ne $config.loaderVersion){throw 'Loader version changed'}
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
cmd.exe /d /c "gh api $endpoint > ceiling-baseline-artifact-0.7.17.zip"
if($LASTEXITCODE -ne 0){throw 'Baseline download failed'}
if(("sha256:"+((Get-FileHash ceiling-baseline-artifact-0.7.17.zip -Algorithm SHA256).Hash.ToLowerInvariant())) -cne $pin.digest){throw 'Baseline artifact SHA256 mismatch'}
Expand-Archive -LiteralPath ceiling-baseline-artifact-0.7.17.zip -DestinationPath ceiling-folder-input-0.7.17
$core="update2-output/initial-$Year/version/PBCord.dll"
python tools/update2/ceiling-folder/pack-from-0.7.17.py --year $Year --core $core
if($LASTEXITCODE -ne 0){throw 'Baseline or package verification failed'}
dotnet run --project tools/update2/live-alpha/Verify/Verify.csproj -c Release -- ceiling-folder-baseline-0.7.17 ceiling-folder-output-0.7.17 PBCord $Year $config.version $v bootstrap/PBCord.Bootstrap.dll version/PBCord.Loader.dll version/PBCord.dll PBCord.addin $env:GITHUB_SHA
if($LASTEXITCODE -ne 0){throw 'Hot metadata and rollback checks failed'}
$root="ceiling-folder-kit-0.7.17/PBCord/Alpha/Revit$Year"
$versionDir=Join-Path $root $v
New-Item -ItemType Directory -Force $versionDir | Out-Null
$stem="PBCord-v$v-Revit$Year"
Copy-Item "ceiling-folder-output-0.7.17/$stem.zip" $versionDir
Copy-Item "ceiling-folder-output-0.7.17/$stem-release.txt" $versionDir
Copy-Item "ceiling-folder-output-0.7.17/$stem-release.txt" "$root/latest.txt"
@("Alpha acceptance only; not Stable.","Source=$env:GITHUB_SHA; Baseline=$($config.commit); Revit=$Year; Version=$v","Use Folder source and select the extracted kit root. Requires exact Update 2.1 $($config.version) Alpha seed. No live Revit execution.") | Set-Content ceiling-folder-kit-0.7.17/REPORT.txt -Encoding ascii
