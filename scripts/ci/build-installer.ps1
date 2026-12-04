# Compiles installer/kb-orbit.iss with Inno Setup 6 (installed via Chocolatey if the runner lacks it).
param([Parameter(Mandatory)] [string] $Publish, [Parameter(Mandatory)] [string] $Version, [Parameter(Mandatory)] [string] $InfoVersion, [Parameter(Mandatory)] [string] $Out)
$ErrorActionPreference = "Stop"
$iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
  choco install innosetup --no-progress -y | Out-Host
  $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
}
New-Item -ItemType Directory -Force -Path $Out | Out-Null
& $iscc "/DAppVersion=$Version" "/DAppInfoVersion=$InfoVersion" "/DPublishDir=$((Resolve-Path $Publish).Path)" "/O$((Resolve-Path $Out).Path)" "installer\kb-orbit.iss"
if ($LASTEXITCODE -ne 0) { throw "ISCC failed ($LASTEXITCODE)" }
