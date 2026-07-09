#!/usr/bin/env bash
# Buduje obrazy Docker BikeRoutes i zapisuje je do plików .tar do wgrania w Portainer.
# Użycie:  bash scripts/build-images.sh
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
OUT="$ROOT/dist-images"
mkdir -p "$OUT"

echo "==> Buduję obraz aplikacji (bikeroutes-app:latest)..."
docker build -t bikeroutes-app:latest "$ROOT"

echo "==> Buduję obraz GraphHopper (bikeroutes-graphhopper:latest)..."
docker build -t bikeroutes-graphhopper:latest "$ROOT/graphhopper"

echo "==> Zapisuję obrazy do plików .tar w $OUT ..."
docker save bikeroutes-app:latest         -o "$OUT/bikeroutes-app.tar"
docker save bikeroutes-graphhopper:latest -o "$OUT/bikeroutes-graphhopper.tar"

echo ""
echo "Gotowe. Pliki w $OUT:"
ls -lh "$OUT"
echo ""
echo "Dalej:"
echo "  1. Portainer -> Images -> Import -> wgraj oba pliki .tar"
echo "  2. Umieść poland-latest.osm.pbf w katalogu gh-data na NAS-ie"
echo "  3. Portainer -> Stacks -> Add stack -> wklej treść portainer-stack.yml"
