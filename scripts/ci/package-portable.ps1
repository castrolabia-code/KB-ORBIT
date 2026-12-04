# Builds the portable ZIP. portable.flag makes KB-ORBIT keep its data in .\OrbitData next to the exe.
param([Parameter(Mandatory)] [string] $Publish, [Parameter(Mandatory)] [string] $Version, [Parameter(Mandatory)] [string] $Out)
$ErrorActionPreference = "Stop"
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$stage = Join-Path ([IO.Path]::GetTempPath()) "KB-ORBIT-portable"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
Copy-Item $Publish $stage -Recurse
Set-Content -Path (Join-Path $stage "portable.flag") -Value "KB - ORBIT portable mode: data is stored in .\OrbitData" -Encoding utf8
Copy-Item LICENSE, THIRD_PARTY_NOTICES.md, README.md $stage -ErrorAction SilentlyContinue
$zip = Join-Path $Out "KB-ORBIT-$Version-win-x64-portable.zip"
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $zip -CompressionLevel Optimal -Force
Write-Host "portable: $zip ($([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB)"
