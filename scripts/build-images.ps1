# Buduje obrazy Docker BikeRoutes i zapisuje je do plikow .tar do wgrania w Portainer.
# Uzycie:  powershell -ExecutionPolicy Bypass -File scripts\build-images.ps1
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$out = Join-Path $root "dist-images"
New-Item -ItemType Directory -Force -Path $out | Out-Null

Write-Host "==> Buduje obraz aplikacji (bikeroutes-app:latest)..." -ForegroundColor Cyan
docker build -t bikeroutes-app:latest $root
if ($LASTEXITCODE -ne 0) { throw "Budowanie bikeroutes-app nie powiodlo sie" }

Write-Host "==> Buduje obraz GraphHopper (bikeroutes-graphhopper:latest)..." -ForegroundColor Cyan
docker build -t bikeroutes-graphhopper:latest (Join-Path $root "graphhopper")
if ($LASTEXITCODE -ne 0) { throw "Budowanie bikeroutes-graphhopper nie powiodlo sie" }

Write-Host "==> Zapisuje obrazy do plikow .tar w $out ..." -ForegroundColor Cyan
docker save bikeroutes-app:latest         -o (Join-Path $out "bikeroutes-app.tar")
docker save bikeroutes-graphhopper:latest -o (Join-Path $out "bikeroutes-graphhopper.tar")

Write-Host ""
Write-Host "Gotowe. Pliki:" -ForegroundColor Green
Get-ChildItem $out | ForEach-Object { Write-Host ("  {0}  ({1:N0} MB)" -f $_.Name, ($_.Length / 1MB)) }
Write-Host ""
Write-Host "Dalej:"
Write-Host "  1. Portainer -> Images -> Import -> wgraj oba pliki .tar"
Write-Host "  2. Umiesc poland-latest.osm.pbf w katalogu gh-data na NAS-ie"
Write-Host "  3. Portainer -> Stacks -> Add stack -> wklej tresc portainer-stack.yml"
