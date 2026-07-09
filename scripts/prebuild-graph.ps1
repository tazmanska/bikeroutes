# Buduje graf GraphHoppera LOKALNIE (ciezki import), zeby NAS tylko go WCZYTYWAL.
# Import to najciezsza czesc - wykonaj go na PC, a NAS niech tylko wczyta gotowy graf (~150-250 MB RAM).
#
# Kroki:
#   1) Pobierz region i zapisz jako graphhopper\data\poland-latest.osm.pbf
#      (np. https://download.geofabrik.de/europe/poland/podkarpackie-latest.osm.pbf)
#   2) Uruchom ten skrypt (musi dzialac tam, gdzie Docker moze montowac katalog -
#      dysk lokalny, NIE zmapowany dysk sieciowy).
#   3) Skopiuj powstaly katalog graphhopper\data\graph-cache do gh-data na NAS-ie.
#   4) Wdroz stack - GraphHopper tylko wczyta gotowy graf.
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot
$data = Join-Path $root "graphhopper\data"
$pbf = Join-Path $data "poland-latest.osm.pbf"

if (-not (Test-Path $pbf)) {
    throw "Brak pliku mapy: $pbf. Pobierz region i zapisz pod ta nazwa."
}

Write-Host "==> Buduje obraz GraphHoppera..."
docker build -t bikeroutes-graphhopper:latest (Join-Path $root "graphhopper")
if ($LASTEXITCODE -ne 0) { throw "Budowanie obrazu nie powiodlo sie" }

Write-Host "==> Usuwam stary graf (jesli byl)..."
Remove-Item (Join-Path $data "graph-cache") -Recurse -Force -ErrorAction SilentlyContinue

Write-Host "==> Importuje graf lokalnie (--import). To potrwa kilka minut (sortowanie MMAP)..."
docker rm -f bikeroutes-prebuild 2>$null | Out-Null
# --import: zbuduj graf i zakoncz (bez serwera). Entrypoint kieruje graf do /data/graph-cache.
docker run --rm --name bikeroutes-prebuild -v "${data}:/data" bikeroutes-graphhopper:latest --import
if ($LASTEXITCODE -ne 0) { throw "Import nie powiodl sie - sprawdz komunikaty powyzej." }

Write-Host ""
Write-Host "GOTOWE. Graf zbudowany w: $data\graph-cache"
Write-Host "Skopiuj katalog 'graph-cache' do gh-data na NAS-ie, potem wdroz stack."
