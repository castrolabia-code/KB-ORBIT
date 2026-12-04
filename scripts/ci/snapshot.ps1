# Runs KB-ORBIT in snapshot mode: renders the real views for every theme to PNG.
# Exit code 0 = all views rendered; anything else fails the build (runtime smoke test).
param([Parameter(Mandatory)] [string] $Exe, [Parameter(Mandatory)] [string] $Out)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$outFull = (Resolve-Path $Out).Path
$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $Exe -ArgumentList @("--snapshot", "`"$outFull`"") -PassThru
if (-not $p.WaitForExit(600000)) { $p.Kill(); throw "snapshot run timed out" }
$sw.Stop()
Write-Host ("snapshot run: exit {0} in {1:n1} s" -f $p.ExitCode, $sw.Elapsed.TotalSeconds)
$report = Join-Path $outFull "snapshot-report.json"
if (Test-Path $report) { Get-Content $report | Write-Host } else { Write-Host "no report written" }
$pngs = @(Get-ChildItem $outFull -Filter *.png)
Write-Host "$($pngs.Count) images"
# Logs from the isolated data folder are copied by the app into the report; also look for crash logs.
Get-ChildItem $env:TEMP -Directory -Filter "kb-orbit-snapshot-*" -ErrorAction SilentlyContinue | ForEach-Object {
  Get-ChildItem $_.FullName -Recurse -Filter *.log | ForEach-Object { Write-Host "--- $($_.FullName)"; Get-Content $_.FullName -Tail 80 }
}
if ($p.ExitCode -ne 0 -or $pngs.Count -eq 0) { throw "snapshot mode failed (exit $($p.ExitCode))" }
