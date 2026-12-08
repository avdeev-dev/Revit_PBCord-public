param([Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$RevitVersion)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '../..')
$p=Get-Content tools/update2/product.json -Raw | ConvertFrom-Json
$v=(Get-Content VERSION.txt -Raw).Trim()
$lv=(Get-Content src/Loader/VERSION.txt -Raw).Trim()
if($v -notmatch '^\d+\.\d+\.\d+$' -or $lv -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid product or loader version'}
$parsed=[version]$v
$hot1="$($parsed.Major).$($parsed.Minor).$($parsed.Build+1)"
$hot2="$($parsed.Major).$($parsed.Minor).$($parsed.Build+2)"
$full="$($parsed.Major).$($parsed.Minor).$($parsed.Build+3)"
$root=Join-Path (Get-Location) 'update2-output'
$out=Join-Path $root "Revit$RevitVersion"
if(Test-Path $out){throw 'Fresh output required'}
New-Item -ItemType Directory -Force $out | Out-Null
$tf=switch($RevitVersion){'2024'{'net48'} '2027'{'net10.0'} default{'net8.0'}}
python tests/static_check.py
if($LASTEXITCODE -ne 0){throw 'Static source regression checks failed'}
if($p.product -eq 'WFAS_Calculations'){
    dotnet run --project tests/Calculations/Checks.csproj -c Release
    if($LASTEXITCODE -ne 0){throw 'Calculation regressions failed'}
}else{
    foreach($suite in @("GeometrySmoke","RuntimeSmoke","SourceImportSmoke","ProductSmoke")){
        $suiteOut=Join-Path (Get-Location).Path "tests/PlatformSmoke/$suite/bin/validation/$tf"
        dotnet build "tests/PlatformSmoke/$suite/$suite.csproj" -c Release -o $suiteOut "-p:TestTargetFramework=$tf"
        if($LASTEXITCODE -ne 0){throw "Regression build failed: $suite"}
        if($tf -eq 'net48'){& (Join-Path $suiteOut "$suite.exe")}else{dotnet (Join-Path $suiteOut "$suite.dll")}
        if($LASTEXITCODE -ne 0){throw "Regression test failed: $suite"}
    }
}
if($RevitVersion -eq '2024'){
    dotnet build tools/update2/Metadata48/Metadata48.csproj -c Release --no-incremental
    if($LASTEXITCODE -ne 0){throw 'Isolated metadata build failed'}
}
function Build([string]$Project,[string]$ProductVersion,[string]$LoaderVersion){
    dotnet build $Project -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' "-p:PluginVersion=$ProductVersion" "-p:LoaderVersion=$LoaderVersion" "-p:WFASUpdate2Metadata48=$($RevitVersion -eq '2024')" --no-incremental
    if($LASTEXITCODE -ne 0){throw "Build failed: $Project"}
}
$bootDll="src/Bootstrap/bin/Release/$RevitVersion/$($p.bootstrap).dll"
$coreDll="$($p.coreOutput)/$RevitVersion/$($p.core).dll"
$loaderDll="src/Loader/bin/Release/$RevitVersion/$($p.loader).dll"
$bp="bootstrap/$($p.bootstrap).dll"
$lp="version/$($p.loader).dll"
$cp="version/$($p.core).dll"
$addin=$p.addin
function RequireVersion([string]$Path,[string]$Version){
    if(!(Test-Path $Path -PathType Leaf)){throw "Missing DLL: $Path"}
    if([Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $Path).Path).Version.ToString() -ne $Version){throw "Unexpected version: $Path"}
}
Build "src/Bootstrap/$($p.bootstrap).csproj" $v $lv
RequireVersion $bootDll '2.1.0.0'
Build $p.loaderProject $v $lv
RequireVersion $loaderDll "$lv.0"
function Stage([string]$Version,[string]$Name,[string]$LoaderSource){
    $stage=Join-Path $root "$Name-$RevitVersion"
    if(Test-Path $stage){throw 'Fresh stage required'}
    New-Item -ItemType Directory -Force "$stage/bootstrap","$stage/version" | Out-Null
    Build $p.coreProject $Version $lv
    RequireVersion $coreDll "$Version.0"
    Copy-Item $bootDll "$stage/$bp"
    Copy-Item $LoaderSource "$stage/$lp"
    Copy-Item $coreDll "$stage/$cp"
    Copy-Item "tools/update2/$addin" "$stage/$addin"
    return $stage
}
function Pack([string]$Stage,[string]$Version,[string]$Channel,[string]$Destination){
    python tools/update2/update2_package.py --stage $Stage --out $Destination --product $p.product --year $RevitVersion --version $Version --channel $Channel --commit $env:GITHUB_SHA --contract 2 --bootstrap $bp --loader $lp --core $cp --addin $addin
    if($LASTEXITCODE -ne 0){throw 'Package creation failed'}
}
# Build logs must not be captured as part of the stage path.
$initial=Join-Path $root "initial-$RevitVersion"
Stage $v 'initial' $loaderDll | Out-Host
Pack $initial $v Stable "$out/STABLE_CANDIDATE"
Pack $initial $v Alpha "$out/ALPHA_CANDIDATE"
$first=Join-Path $root "hot1-$RevitVersion"
$second=Join-Path $root "hot2-$RevitVersion"
Stage $hot1 'hot1' "$initial/$lp" | Out-Host
Pack $first $hot1 Stable "$out/TEST_HOT_ONLY"
Stage $hot2 'hot2' "$initial/$lp" | Out-Host
Pack $second $hot2 Stable "$out/TEST_HOT_ONLY"
Build $p.loaderProject $full $full
RequireVersion $loaderDll "$full.0"
$fullStage=Join-Path $root "full-$RevitVersion"
Stage $full 'full' $loaderDll | Out-Host
Pack $fullStage $full Stable "$out/TEST_FULL_ONLY"
dotnet build tools/update2/Smoke/Smoke.csproj -c Release -f $tf
if($LASTEXITCODE -ne 0){throw 'Package smoke build failed'}
$smoke="tools/update2/Smoke/bin/Release/$tf"
$smokeArgs=@($out,$p.product,$RevitVersion,$v,$hot1,$hot2,$full,$bp,$lp,$cp,$addin)
if($tf -eq 'net48'){& "$smoke/Smoke.exe" @smokeArgs | Tee-Object -FilePath "$out/SMOKE.txt"}
else{dotnet "$smoke/Smoke.dll" @smokeArgs | Tee-Object -FilePath "$out/SMOKE.txt"}
if($LASTEXITCODE -ne 0){throw 'Actual package smoke failed'}
$uiTf=switch($RevitVersion){'2024'{'net48'} '2027'{'net10.0-windows'} default{'net8.0-windows'}}
dotnet build tools/update2/UiSmoke/UiSmoke.csproj -c Release -f $uiTf
if($LASTEXITCODE -ne 0){throw 'WPF smoke build failed'}
$ui="tools/update2/UiSmoke/bin/Release/$uiTf"
if($uiTf -eq 'net48'){& "$ui/UiSmoke.exe" | Tee-Object -FilePath "$out/UI_SMOKE.txt"}
else{dotnet "$ui/UiSmoke.dll" | Tee-Object -FilePath "$out/UI_SMOKE.txt"}
if($LASTEXITCODE -ne 0){throw 'WPF smoke failed'}
$stem="$($p.product)-v$v-Revit$RevitVersion"
function Migration([string]$Channel,[string]$Destination){
    $folder="$Destination/$($p.installFolder)"
    New-Item -ItemType Directory -Force $folder | Out-Null
    Copy-Item "$initial/$addin" $Destination
    Copy-Item "$initial/$bp" $folder
    $source="$out/$($Channel.ToUpperInvariant())_CANDIDATE"
    Copy-Item "$source/$stem.zip" "$folder/seed.zip"
    Copy-Item "$source/$stem-release.txt" "$folder/seed-release.txt"
    if($Channel -eq 'Alpha'){"Alpha" | Set-Content "$folder/seed-alpha.opt-in" -Encoding ascii}
}
Migration 'Stable' "$out/MIGRATION_STABLE_DEFAULT"
Migration 'Alpha' "$out/MIGRATION_ALPHA_OPT_IN"
@("Product=$($p.product); Version=$v; Loader=$lv; Revit=$RevitVersion; Commit=$env:GITHUB_SHA","DefaultChannel=Stable","PublicReleaseApproved=false","All bundles are test candidates. No installation or live Revit execution.","CoreSource=$((Get-Content src/Bootstrap/WFAS_CORE_SOURCE.txt -Raw).Trim())") | Set-Content "$out/BUILD_REPORT.txt" -Encoding ascii
