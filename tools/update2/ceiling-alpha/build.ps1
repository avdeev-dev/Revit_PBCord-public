param([Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$Year)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '../../..')
$config=Get-Content tools/update2/ceiling-alpha/baseline.json -Raw | ConvertFrom-Json
$v=(Get-Content VERSION.txt -Raw).Trim()
if($v -ne $config.next -or $env:GITHUB_REPOSITORY -cne $config.repository){throw 'Wrong target'}
if((Get-Content src/Loader/VERSION.txt -Raw).Trim() -ne $config.loaderVersion){throw 'Loader version changed'}
$tf=switch($Year){'2024'{'net48'} '2027'{'net10.0'} default{'net8.0'}}
foreach($suite in @('GeometrySmoke','RuntimeSmoke','SourceImportSmoke','ProductSmoke')){
    $suiteOut=Join-Path (Get-Location).Path "tests/PlatformSmoke/$suite/bin/validation/$tf"
    dotnet build "tests/PlatformSmoke/$suite/$suite.csproj" -c Release -o $suiteOut "-p:TestTargetFramework=$tf"
    if($LASTEXITCODE -ne 0){throw "Regression build failed: $suite"}
    if($tf -eq 'net48'){& (Join-Path $suiteOut "$suite.exe")}else{dotnet (Join-Path $suiteOut "$suite.dll")}
    if($LASTEXITCODE -ne 0){throw "Regression failed: $suite"}
}
$stem="PBCord-v$($config.version)-Revit$Year"
gh release download $config.tag --repo $config.repository --pattern "$stem.zip" --pattern "$stem-release.txt" --dir ceiling-alpha-input
if($LASTEXITCODE -ne 0){throw 'Published Alpha baseline unavailable'}
dotnet build PBCord.csproj -c Release "-p:RevitVersion=$Year" "-p:PluginVersion=$v" "-p:LoaderVersion=$($config.loaderVersion)" '-p:DeployToRevit=false' "-p:WFASUpdate2Metadata48=$($Year -eq '2024')" --no-incremental
if($LASTEXITCODE -ne 0){throw 'Core build failed'}
python tools/update2/ceiling-alpha/pack.py --year $Year --core "bin/Release/$Year/PBCord.dll"
if($LASTEXITCODE -ne 0){throw 'Baseline or package verification failed'}
dotnet run --project tools/update2/live-alpha/Verify/Verify.csproj -c Release -- ceiling-alpha-baseline ceiling-alpha-output PBCord $Year $config.version $v bootstrap/PBCord.Bootstrap.dll version/PBCord.Loader.dll version/PBCord.dll PBCord.addin $env:GITHUB_SHA
if($LASTEXITCODE -ne 0){throw 'Hot metadata and rollback checks failed'}
@("REVIEW ONLY: no live Revit execution or release publication.","Source=$env:GITHUB_SHA; Baseline=$($config.commit); Revit=$Year; Version=$v","Regression suites and actual package/PE hot transition checks passed. Bootstrap/Loader/addin copied from published Alpha.") | Set-Content ceiling-alpha-output/REPORT.txt -Encoding ascii
