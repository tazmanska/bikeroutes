#!/usr/bin/env bash
# Buduje graf GraphHoppera LOKALNIE (ciężki import), żeby NAS musiał go tylko WCZYTAĆ.
#   1) Pobierz region i zapisz jako graphhopper/data/poland-latest.osm.pbf
#   2) Uruchom ten skrypt.
#   3) Skopiuj graphhopper/data/graph-cache do gh-data na NAS-ie i wdróż stack.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
DATA="$ROOT/graphhopper/data"
PBF="$DATA/poland-latest.osm.pbf"

if [ ! -f "$PBF" ]; then
  echo "Brak pliku mapy: $PBF" >&2
  echo "Pobierz region (np. podkarpackie) i zapisz pod tą nazwą." >&2
  exit 1
fi

echo "==> Buduję obraz GraphHoppera..."
docker build -t bikeroutes-graphhopper:latest "$ROOT/graphhopper"

echo "==> Usuwam stary graf (jeśli był)..."
rm -rf "$DATA/graph-cache"

echo "==> Importuję graf lokalnie (ciężka operacja — na PC, nie na NAS-ie)..."
docker rm -f bikeroutes-prebuild 2>/dev/null || true
docker run -d --name bikeroutes-prebuild -v "$DATA:/data" bikeroutes-graphhopper:latest >/dev/null

done=0
for _ in $(seq 1 180); do
  sleep 5
  if docker logs bikeroutes-prebuild 2>&1 | grep -q "Started .*Server"; then done=1; break; fi
done
docker rm -f bikeroutes-prebuild >/dev/null

if [ "$done" = "1" ]; then
  echo ""
  echo "GOTOWE. Graf w: $DATA/graph-cache"
  echo "Skopiuj katalog 'graph-cache' do gh-data na NAS-ie, potem wdróż stack."
else
  echo "Import nie zakończył się poprawnie — sprawdź 'docker logs bikeroutes-prebuild'." >&2
  exit 1
fi
