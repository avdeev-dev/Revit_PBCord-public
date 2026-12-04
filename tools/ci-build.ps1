param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('2024','2025','2026','2027')]
    [string]$RevitVersion,
    [string]$WorkerRuntime = '',
    [switch]$RequireApprovedWorker,
    [switch]$SimpleHotUpdate
)
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$version = (Get-Content VERSION.txt -Raw).Trim()
$loaderVersion = (Get-Content src/Loader/VERSION.txt -Raw).Trim()
if ($loaderVersion -notmatch '^\d+\.\d+\.\d+$' -or [version]$loaderVersion -gt [version]$version) { throw 'Invalid loader version' }
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'Invalid version' }
$root = (Get-Location).Path
$out = Join-Path $root 'ci-output'
$stage = Join-Path $root ("ci-stage-" + [guid]::NewGuid().ToString('N'))
$plugin = Join-Path $stage 'PBCord'
New-Item -ItemType Directory -Force $out,$plugin,(Join-Path $root 'logs') | Out-Null
$report = Join-Path $root "logs/build_$RevitVersion.log"
"Version=$version; Revit=$RevitVersion; Commit=$env:GITHUB_SHA" | Set-Content $report
try {
foreach ($project in @('PBCord.csproj','src/Loader/PBCord.Loader.csproj')) {
    & dotnet build $project -c Release "-p:RevitVersion=$RevitVersion" '-p:DeployToRevit=false' --no-incremental 2>&1 | Tee-Object -FilePath $report -Append
    if ($LASTEXITCODE -ne 0) { throw "Build failed: $project" }
}
$dll = "bin/Release/$RevitVersion/PBCord.dll"
if (!(Test-Path $dll -PathType Leaf)) { throw "Missing assembly: $dll" }
$av = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $dll).Path).Version.ToString()
if ($av -ne "$version.0") { throw "Assembly version mismatch: $av ($dll)" }
Copy-Item $dll $plugin
$dll = "src/Loader/bin/Release/$RevitVersion/PBCord.Loader.dll"
if (!(Test-Path $dll -PathType Leaf)) { throw "Missing assembly: $dll" }
$av = [Reflection.AssemblyName]::GetAssemblyName((Resolve-Path $dll).Path).Version.ToString()
if ($av -ne "$loaderVersion.0") { throw "Loader version mismatch: $av ($dll)" }
Copy-Item $dll $plugin
Copy-Item 'PBCord.addin' $stage


$workerState = 'not-applicable'
if ($SimpleHotUpdate) {
    $workerState = 'simple-external-approval'
    $unexpectedWorker = Get-ChildItem $stage -File -Recurse | Where-Object { $_.Name -like 'MetadataWorker*' }
    if ($unexpectedWorker) { throw 'Simple Hot Update package must not contain MetadataWorker files' }
} else {
    # The common producer reads the exact reviewed pins compiled into this product.
    $workerArgs = @('tools/package_worker.py','attach',$stage,'src/Loader/PublicUpdate/MetadataWorkerPackage.cs','--product','PBCord','--year',$RevitVersion)
    if ($WorkerRuntime) { $workerArgs += @('--runtime',$WorkerRuntime) }
    if ($RequireApprovedWorker) { $workerArgs += '--require-approved' }
    $workerState = & python @workerArgs
    if ($LASTEXITCODE -ne 0) { throw 'Worker package validation failed' }
    if ($workerState -notin @('legacy-review-only','approved-closure','not-applicable')) { throw 'Unknown worker package state' }
}

Get-ChildItem $stage -File -Recurse | Sort-Object FullName | ForEach-Object {
    $rel = [IO.Path]::GetRelativePath($stage,$_.FullName)
    "$((Get-FileHash $_.FullName -Algorithm SHA256).Hash)|$rel"
} | Set-Content (Join-Path $stage 'SHA256SUMS.txt') -Encoding ascii
$zip = Join-Path $out ('PBCord_v{0}_Revit{1}.zip' -f $version,$RevitVersion)
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip -Force
"$((Get-FileHash $zip -Algorithm SHA256).Hash)  $(Split-Path $zip -Leaf)" | Set-Content (Join-Path $out 'SHA256.txt') -Encoding ascii
'Compilation and packaging succeeded. Runtime and installation testing not performed.' | Add-Content $report
@("Version=$version; Revit=$RevitVersion; Commit=$env:GITHUB_SHA","Version=$version","Revit=$RevitVersion","Commit=$env:GITHUB_SHA","WorkerState=$workerState","PublicReleaseApproved=false","Compilation and packaging succeeded; runtime acceptance not performed.") | Set-Content (Join-Path $out 'BUILD_REPORT.txt') -Encoding ascii
} finally {
    for ($attempt=0; $attempt -lt 5; $attempt++) {
        if (!(Test-Path $stage)) { break }
        try { Remove-Item $stage -Recurse -Force -ErrorAction Stop; break }
        catch {
            if ($attempt -eq 4) { Write-Warning "Temporary staging cleanup failed: $stage"; break }
            Start-Sleep -Milliseconds 500
        }
    }
}
