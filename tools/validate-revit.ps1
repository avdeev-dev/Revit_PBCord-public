param(
    [Parameter(Mandatory=$true)]
    [ValidateSet('2024','2025','2026','2027')]
    [string]$RevitVersion,
    [string]$WorkerRuntime = '',
    [switch]$RequireApprovedWorker,
    [switch]$SimpleHotUpdate
)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    # The same validation entry point is used on hosted, self-hosted and local builds.
    & python -X utf8 tools/package_worker.py self-test
    if ($LASTEXITCODE -ne 0) { throw 'Worker packaging fixtures failed' }
    & python -X utf8 tests/static_check.py
    if ($LASTEXITCODE -ne 0) { throw 'Static source checks failed' }

    Write-Host "Hot update tests: Revit $RevitVersion"
    python -X utf8 tests/HotUpdateSmoke/extract_storage.py
    if ($LASTEXITCODE -ne 0) { throw "Hot update smoke test failed ($LASTEXITCODE)" }
    $test = "tests/HotUpdateSmoke"
    $year = $RevitVersion
    $tf = if ($year -eq "2024") { "net48" } elseif ($year -eq "2027") { "net10.0" } else { "net8.0" }
    $wrongYear = if ($year -eq "2024") { "2025" } else { "2024" }
    dotnet build "$test/HotUpdateSmoke.csproj" -c Release -o "$test/host" "-p:TestTargetFramework=$tf" "-p:FixtureYear=$year"
    if ($LASTEXITCODE -ne 0) { throw "Hot update smoke test failed ($LASTEXITCODE)" }
    $extension = if ($tf -eq "net48") { "exe" } else { "dll" }
    $hostDll = (Resolve-Path "$test/host/HotUpdateSmoke.$extension").Path
    $fixtures = @(
      @{n="base";v="1.0.0";y=$year;c="2";d="BASE"},
      @{n="next";v="2.0.0";y=$year;c="2";d="NEXT"},
      @{n="wrongyear";v="3.0.0";y=$wrongYear;c="2";d="YEAR"},
      @{n="wrongcontract";v="3.0.0";y=$year;c="1";d="CONTRACT"},
      @{n="broken";v="4.0.0";y=$year;c="2";d="BROKEN"},
      @{n="execfailure";v="5.0.0";y=$year;c="2";d="EXECFAIL"}
    )
    foreach ($f in $fixtures) {
      dotnet build "$test/Fixture/Fixture.csproj" -c Release -t:Rebuild -o "$test/fixtures/$($f.n)" "-p:TestTargetFramework=$tf" "-p:HostDll=$hostDll" "-p:Version=$($f.v)" "-p:FixtureYear=$($f.y)" "-p:FixtureContract=$($f.c)" "-p:DefineConstants=$($f.d)"
      if ($LASTEXITCODE -ne 0) { throw "Hot update smoke test failed ($LASTEXITCODE)" }
    }
    if ($tf -eq "net48") { & $hostDll "$test/fixtures" $year } else { dotnet $hostDll "$test/fixtures" $year }
    if ($LASTEXITCODE -ne 0) { throw "Hot update smoke test failed ($LASTEXITCODE)" }

    Write-Host "Platform and product regression tests"
    $tf = if ($RevitVersion -eq "2024") { "net48" } elseif ($RevitVersion -eq "2027") { "net10.0" } else { "net8.0" }
    foreach ($suite in @("GeometrySmoke","RuntimeSmoke","SourceImportSmoke","ProductSmoke")) {
      $suiteOut = Join-Path (Get-Location).Path "tests/PlatformSmoke/$suite/bin/validation/$tf"
      dotnet build "tests/PlatformSmoke/$suite/$suite.csproj" -c Release -o $suiteOut "-p:TestTargetFramework=$tf"
      if ($LASTEXITCODE -ne 0) { throw "Regression build failed: $suite ($LASTEXITCODE)" }
      if ($tf -eq "net48") { & (Join-Path $suiteOut "$suite.exe") } else { dotnet (Join-Path $suiteOut "$suite.dll") }
      if ($LASTEXITCODE -ne 0) { throw "Regression test failed: $suite ($LASTEXITCODE)" }
    }

    & ./tools/ci-build.ps1 -RevitVersion $RevitVersion -WorkerRuntime $WorkerRuntime -RequireApprovedWorker:$RequireApprovedWorker -SimpleHotUpdate:$SimpleHotUpdate
    & ./tests/verify_loader_pin.ps1 -RevitVersion $RevitVersion
    if ($SimpleHotUpdate) { & python -X utf8 tests/verify_package.py $RevitVersion --simple } else { & python -X utf8 tests/verify_package.py $RevitVersion }
    if ($LASTEXITCODE -ne 0) { throw 'Package verification failed' }
    Write-Host "PASS: complete automated acceptance for Revit $RevitVersion"
} finally {
    Pop-Location
}
