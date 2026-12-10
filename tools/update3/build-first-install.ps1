param([Parameter(Mandatory=$true)][ValidateSet('2024','2025','2026','2027')][string]$RevitVersion)
$ErrorActionPreference='Stop'
Set-Location (Join-Path $PSScriptRoot '../..')
$version=(Get-Content VERSION.txt -Raw).Trim()
$commit=$env:GITHUB_SHA
if($version -ne '0.7.28' -or $commit -notmatch '^[0-9a-f]{40}$outRoot='tasks-output/UPDATE3_FULL_INSTALL'
$out=Join-Path $outRoot "Revit$RevitVersion"
if(Test-Path $out){throw 'Fresh Update3 installer output required'}
New-Item -ItemType Directory -Force $out | Out-Null
$loaderVersion=(Get-Content src/Loader/VERSION.txt -Raw).Trim()
$tf=switch($RevitVersion){'2024'{'net48'} '2027'{'net10.0'} default{'net8.0'}}
python -X utf8 tests/static_check.py
if($LASTEXITCODE -ne 0){throw 'Static checks failed'}
foreach($suite in @("GeometrySmoke","RuntimeSmoke","SourceImportSmoke","ProductSmoke")){
    $suiteOut=Join-Path (Get-Location).Path "tests/PlatformSmoke/$suite/bin/validation/$tf"
    dotnet build "tests/PlatformSmoke/$suite/$suite.csproj" -c Release -o $suiteOut "-p:TestTargetFramework=$tf"
    if($LASTEXITCODE -ne 0){throw "Regression build failed: $suite"}
    if($tf -eq 'net48'){& (Join-Path $suiteOut "$suite.exe")}else{dotnet (Join-Path $suiteOut "$suite.dll")}
    if($LASTEXITCODE -ne 0){throw "Regression test failed: $suite"}
}
if($RevitVersion -eq '2024'){
    dotnet build tools/update2/Metadata48/Metadata48.csproj -c Release --no-incremental
    if($LASTEXITCODE -ne 0){throw 'Isolated metadata build failed'}
}
foreach($project in @('PBCord.csproj','src/Loader/PBCord.Loader.csproj')){
    dotnet build $project -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' "-p:PluginVersion=$version" "-p:LoaderVersion=$loaderVersion" "-p:WFASUpdate2Metadata48=$($RevitVersion -eq '2024')" --no-incremental
    if($LASTEXITCODE -ne 0){throw "Build failed: $project"}
}
& ./tools/update3/build-bootstrap.ps1 -RevitVersion $RevitVersion
if($LASTEXITCODE -ne 0){throw 'Update3 Bootstrap build failed'}
$core="bin/Release/$RevitVersion/PBCord.dll"
$loader="src/Loader/bin/Release/$RevitVersion/PBCord.Loader.dll"
$bootstrap="src/Bootstrap/Update3/bin/Release/$RevitVersion/PBCord.Bootstrap.dll"
foreach($path in @($core,$loader,$bootstrap)){if(!(Test-Path $path -PathType Leaf)){throw "Missing build output: $path"}}
$stage=Join-Path $env:RUNNER_TEMP ("WFAS_Update3_PBCord_Stage_"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$stage/bootstrap","$stage/version" | Out-Null
Copy-Item $bootstrap "$stage/bootstrap/PBCord.Bootstrap.dll"
Copy-Item $loader "$stage/version/PBCord.Loader.dll"
Copy-Item $core "$stage/version/PBCord.dll"
Copy-Item 'tools/update3/PBCord.addin' "$stage/PBCord.addin"
python tools/update3/test_pack.py
if($LASTEXITCODE -ne 0){throw 'Update3 packer regression failed'}
$seedOut=Join-Path $env:RUNNER_TEMP ("WFAS_Update3_Seed_"+[guid]::NewGuid().ToString('N'))
python tools/update3/pack.py --stage $stage --out $seedOut --year ([int]$RevitVersion) --version $version --commit $commit --contract 2
if($LASTEXITCODE -ne 0){throw 'Update3 seed producer failed'}
$payload=Join-Path $out 'PAYLOAD'
$plugin=Join-Path $payload 'PBCord'
New-Item -ItemType Directory -Force $plugin | Out-Null
Copy-Item $bootstrap $plugin
Copy-Item (Join-Path $seedOut 'seed.zip') (Join-Path $plugin 'seed.zip')
Copy-Item (Join-Path $seedOut 'seed-release.txt') (Join-Path $plugin 'seed-release.txt')
Copy-Item 'tools/update3/PBCord.addin' (Join-Path $payload 'PBCord.addin')
Copy-Item 'tools/update3/install-full.bat' (Join-Path $out 'INSTALL.bat')
Copy-Item 'tools/update3/README-RU.txt' (Join-Path $out 'README-RU.txt')
Set-Content (Join-Path $out 'revit_version.txt') $RevitVersion -Encoding ascii
dotnet run --project tools/update3/Verify/Verify.csproj -c Release -- (Join-Path $plugin 'seed-release.txt') (Join-Path $plugin 'seed.zip') 'PBCord' $RevitVersion $commit
if($LASTEXITCODE -ne 0){throw 'C# Update3 package verification failed'}
$bootstrapHash=(Get-FileHash $bootstrap -Algorithm SHA256).Hash
$loaderHash=(Get-FileHash $loader -Algorithm SHA256).Hash
$coreHash=(Get-FileHash $core -Algorithm SHA256).Hash
$seedHash=(Get-FileHash (Join-Path $plugin 'seed.zip') -Algorithm SHA256).Hash
$descriptorHash=(Get-FileHash (Join-Path $plugin 'seed-release.txt') -Algorithm SHA256).Hash
@("Product=PBCord","Version=$version","Revit=$RevitVersion","Commit=$commit","BootstrapVersion=3.0.0",
  "BootstrapSHA256=$bootstrapHash","LoaderSHA256=$loaderHash","CoreSHA256=$coreHash",
  "SeedSHA256=$seedHash","DescriptorSHA256=$descriptorHash",
  "InstallMode=Update3 first-install pilot","EmployeeRollout=false",
  "No PowerShell/SDK/EXE dependency on employee workstation") | Set-Content (Join-Path $out 'BUILD_INFO.txt') -Encoding ascii
$rows=Get-ChildItem $out -File -Recurse | Sort-Object FullName | ForEach-Object {
  $relative=[IO.Path]::GetRelativePath($out,$_.FullName).Replace('/','\')
  "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)|$relative"
}
$rows | Set-Content (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
$zipTemp=Join-Path $outRoot "PBCord_${version}_Update3_FirstInstall_Revit${RevitVersion}_PILOT.zip"
Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zipTemp -Force
python tools/update3/verify_outer.py $zipTemp
if($LASTEXITCODE -ne 0){throw 'Outer first-install package verification failed'}
python tools/update3/test_installer.py $zipTemp 'PBCord' 'PBCord' 'PBCord.Bootstrap.dll' $RevitVersion
if($LASTEXITCODE -ne 0){throw 'Windows first-install BAT acceptance failed'}
$zip=Join-Path $out (Split-Path $zipTemp -Leaf)
Copy-Item $zipTemp $zip
Remove-Item $zipTemp -Force
"$((Get-FileHash $zip -Algorithm SHA256).Hash)  $(Split-Path $zip -Leaf)" | Set-Content (Join-Path $out 'FULL_INSTALL_SHA256.txt') -Encoding ascii
Remove-Item -LiteralPath $stage -Recurse -Force
Remove-Item -LiteralPath $seedOut -Recurse -Force
){throw 'Unexpected product version or source commit'}
$checkedOutCommit=(& git rev-parse HEAD 2>$null)
if($LASTEXITCODE -ne 0 -or $checkedOutCommit.Trim() -cne $commit){throw 'Checked-out source commit differs from GITHUB_SHA'}
$outRoot='tasks-output/UPDATE3_FULL_INSTALL'
$out=Join-Path $outRoot "Revit$RevitVersion"
if(Test-Path $out){throw 'Fresh Update3 installer output required'}
New-Item -ItemType Directory -Force $out | Out-Null
$loaderVersion=(Get-Content src/Loader/VERSION.txt -Raw).Trim()
$tf=switch($RevitVersion){'2024'{'net48'} '2027'{'net10.0'} default{'net8.0'}}
python -X utf8 tests/static_check.py
if($LASTEXITCODE -ne 0){throw 'Static checks failed'}
foreach($suite in @("GeometrySmoke","RuntimeSmoke","SourceImportSmoke","ProductSmoke")){
    $suiteOut=Join-Path (Get-Location).Path "tests/PlatformSmoke/$suite/bin/validation/$tf"
    dotnet build "tests/PlatformSmoke/$suite/$suite.csproj" -c Release -o $suiteOut "-p:TestTargetFramework=$tf"
    if($LASTEXITCODE -ne 0){throw "Regression build failed: $suite"}
    if($tf -eq 'net48'){& (Join-Path $suiteOut "$suite.exe")}else{dotnet (Join-Path $suiteOut "$suite.dll")}
    if($LASTEXITCODE -ne 0){throw "Regression test failed: $suite"}
}
if($RevitVersion -eq '2024'){
    dotnet build tools/update2/Metadata48/Metadata48.csproj -c Release --no-incremental
    if($LASTEXITCODE -ne 0){throw 'Isolated metadata build failed'}
}
foreach($project in @('PBCord.csproj','src/Loader/PBCord.Loader.csproj')){
    dotnet build $project -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' "-p:PluginVersion=$version" "-p:LoaderVersion=$loaderVersion" "-p:WFASUpdate2Metadata48=$($RevitVersion -eq '2024')" --no-incremental
    if($LASTEXITCODE -ne 0){throw "Build failed: $project"}
}
& ./tools/update3/build-bootstrap.ps1 -RevitVersion $RevitVersion
if($LASTEXITCODE -ne 0){throw 'Update3 Bootstrap build failed'}
$core="bin/Release/$RevitVersion/PBCord.dll"
$loader="src/Loader/bin/Release/$RevitVersion/PBCord.Loader.dll"
$bootstrap="src/Bootstrap/Update3/bin/Release/$RevitVersion/PBCord.Bootstrap.dll"
foreach($path in @($core,$loader,$bootstrap)){if(!(Test-Path $path -PathType Leaf)){throw "Missing build output: $path"}}
$stage=Join-Path $env:RUNNER_TEMP ("WFAS_Update3_PBCord_Stage_"+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$stage/bootstrap","$stage/version" | Out-Null
Copy-Item $bootstrap "$stage/bootstrap/PBCord.Bootstrap.dll"
Copy-Item $loader "$stage/version/PBCord.Loader.dll"
Copy-Item $core "$stage/version/PBCord.dll"
Copy-Item 'tools/update3/PBCord.addin' "$stage/PBCord.addin"
python tools/update3/test_pack.py
if($LASTEXITCODE -ne 0){throw 'Update3 packer regression failed'}
$seedOut=Join-Path $env:RUNNER_TEMP ("WFAS_Update3_Seed_"+[guid]::NewGuid().ToString('N'))
python tools/update3/pack.py --stage $stage --out $seedOut --year ([int]$RevitVersion) --version $version --commit $commit --contract 2
if($LASTEXITCODE -ne 0){throw 'Update3 seed producer failed'}
$payload=Join-Path $out 'PAYLOAD'
$plugin=Join-Path $payload 'PBCord'
New-Item -ItemType Directory -Force $plugin | Out-Null
Copy-Item $bootstrap $plugin
Copy-Item (Join-Path $seedOut 'seed.zip') (Join-Path $plugin 'seed.zip')
Copy-Item (Join-Path $seedOut 'seed-release.txt') (Join-Path $plugin 'seed-release.txt')
Copy-Item 'tools/update3/PBCord.addin' (Join-Path $payload 'PBCord.addin')
Copy-Item 'tools/update3/install-full.bat' (Join-Path $out 'INSTALL.bat')
Copy-Item 'tools/update3/README-RU.txt' (Join-Path $out 'README-RU.txt')
Set-Content (Join-Path $out 'revit_version.txt') $RevitVersion -Encoding ascii
dotnet run --project tools/update3/Verify/Verify.csproj -c Release -- (Join-Path $plugin 'seed-release.txt') (Join-Path $plugin 'seed.zip') 'PBCord' $RevitVersion $commit
if($LASTEXITCODE -ne 0){throw 'C# Update3 package verification failed'}
$bootstrapHash=(Get-FileHash $bootstrap -Algorithm SHA256).Hash
$loaderHash=(Get-FileHash $loader -Algorithm SHA256).Hash
$coreHash=(Get-FileHash $core -Algorithm SHA256).Hash
$seedHash=(Get-FileHash (Join-Path $plugin 'seed.zip') -Algorithm SHA256).Hash
$descriptorHash=(Get-FileHash (Join-Path $plugin 'seed-release.txt') -Algorithm SHA256).Hash
@("Product=PBCord","Version=$version","Revit=$RevitVersion","Commit=$commit","BootstrapVersion=3.0.0",
  "BootstrapSHA256=$bootstrapHash","LoaderSHA256=$loaderHash","CoreSHA256=$coreHash",
  "SeedSHA256=$seedHash","DescriptorSHA256=$descriptorHash",
  "InstallMode=Update3 first-install pilot","EmployeeRollout=false",
  "No PowerShell/SDK/EXE dependency on employee workstation") | Set-Content (Join-Path $out 'BUILD_INFO.txt') -Encoding ascii
$rows=Get-ChildItem $out -File -Recurse | Sort-Object FullName | ForEach-Object {
  $relative=[IO.Path]::GetRelativePath($out,$_.FullName).Replace('/','\')
  "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)|$relative"
}
$rows | Set-Content (Join-Path $out 'SHA256SUMS.txt') -Encoding ascii
$zipTemp=Join-Path $outRoot "PBCord_${version}_Update3_FirstInstall_Revit${RevitVersion}_PILOT.zip"
Compress-Archive -Path (Join-Path $out '*') -DestinationPath $zipTemp -Force
python tools/update3/verify_outer.py $zipTemp
if($LASTEXITCODE -ne 0){throw 'Outer first-install package verification failed'}
python tools/update3/test_installer.py $zipTemp 'PBCord' 'PBCord' 'PBCord.Bootstrap.dll' $RevitVersion
if($LASTEXITCODE -ne 0){throw 'Windows first-install BAT acceptance failed'}
$zip=Join-Path $out (Split-Path $zipTemp -Leaf)
Copy-Item $zipTemp $zip
Remove-Item $zipTemp -Force
"$((Get-FileHash $zip -Algorithm SHA256).Hash)  $(Split-Path $zip -Leaf)" | Set-Content (Join-Path $out 'FULL_INSTALL_SHA256.txt') -Encoding ascii
Remove-Item -LiteralPath $stage -Recurse -Force
Remove-Item -LiteralPath $seedOut -Recurse -Force
