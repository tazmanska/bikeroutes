# Uruchomienie BikeRoutes na Synology (Portainer, Podkarpackie, tryb ultra-lekki)

Ten scenariusz: słaby NAS, region **podkarpackie**, gotowy (prebudowany) graf,
GraphHopper w limicie **512 MB / 0.3 CPU** (tylko wczytuje graf, bez importu).

Wszystko zweryfikowane w testach: wczytanie grafu bez `.pbf`, serwowanie tras ~132 MB RAM.

---

## CZĘŚĆ 1 — na komputerze (z Docker Desktop)

**1. Zbuduj obrazy do plików `.tar`:**
```powershell
cd Y:\github\BikeRoutes
powershell -ExecutionPolicy Bypass -File scripts\build-images.ps1
```
Powstaną: `dist-images\bikeroutes-app.tar` oraz `dist-images\bikeroutes-graphhopper.tar`.

Graf Podkarpacia jest już gotowy: `dist-graph\podkarpackie-graph-cache.zip`.
Rozpakuj go — otrzymasz katalog `graph-cache`.

---

## CZĘŚĆ 2 — foldery i graf na NAS-ie

**2. Utwórz foldery** (File Station) — w udziale `docker`:
```
docker/bikeroutes/gh-data
docker/bikeroutes/app-data
```
(pełna ścieżka na NAS-ie to zwykle `/volume1/docker/bikeroutes/...`)

**3. Wgraj graf:** skopiuj rozpakowany katalog `graph-cache` do `docker/bikeroutes/gh-data`.
Efekt końcowy:
```
/volume1/docker/bikeroutes/gh-data/graph-cache/   (pliki: edges, nodes, geometry, ...)
```
> Pliku `.pbf` NIE wgrywasz — graf jest gotowy, NAS go tylko wczyta (bez importu).

---

## CZĘŚĆ 3 — wgraj obrazy do Portainera

**4.** Portainer → **Images** → **Import** → wgraj kolejno:
- `bikeroutes-app.tar`
- `bikeroutes-graphhopper.tar`

*(Alternatywa przez SSH:* `sudo docker load -i /volume1/.../bikeroutes-app.tar` *itd.)*

Po imporcie na liście obrazów powinny być `bikeroutes-app:latest` i `bikeroutes-graphhopper:latest`.

---

## CZĘŚĆ 4 — wdróż stack

**5.** Otwórz `portainer-stack.yml` i sprawdź:
- limity są już ustawione na **wariant ultra-lekki** (512 MB / 0.3 CPU / -Xmx350m) — nic nie
  musisz zmieniać, chyba że chcesz importować mapę na NAS-ie (wtedy przełącz na wariant ciężki
  opisany w komentarzu w pliku),
- ścieżki bind-mount pasują do Twojego NAS-a (domyślnie
  `/volume1/docker/bikeroutes/gh-data` i `.../app-data`),
- oba serwisy są w tym samym stacku (jedna sieć `bikeroutes-net`) — NIE twórz kontenerów osobno,
  bo aplikacja nie rozwiąże nazwy `graphhopper`.

**6.** Portainer → **Stacks** → **Add stack**:
- Name: `bikeroutes`
- Web editor: wklej całą zawartość `portainer-stack.yml`
- **Deploy the stack**

---

## CZĘŚĆ 5 — sprawdzenie

**7.** Portainer → **Containers**:
- `bikeroutes-graphhopper` → logi → poczekaj na `Started ... Server ... 0.0.0.0:8989`
  (kilkanaście sekund — tylko wczytuje graf).
- `bikeroutes-app` wstanie po tym, jak GraphHopper przejdzie healthcheck.

**8.** Wejdź w przeglądarce: `http://<IP-NAS>:8200` — powinna pojawić się aplikacja i mapa.
Ustaw start, wygeneruj trasę.

---

## CZĘŚĆ 6 — (opcjonalnie) HTTPS + geolokalizacja

Przycisk „📍 Moja lokalizacja" wymaga **HTTPS** (albo localhost). Aby działał z zewnątrz:

**9.** DSM → **Panel sterowania** → **Portal logowania** → **Zaawansowane** → **Reverse Proxy**:
- Źródło: `https://bikeroutes.twoja-domena` (port 443)
- Cel: `http://localhost:8200`
- Podepnij certyfikat (np. Let's Encrypt).

---

## Najczęstsze problemy

- **GraphHopper próbuje importować / długo się nie podnosi** → w `gh-data` nie ma katalogu
  `graph-cache` (albo wgrałeś jego zawartość bez folderu). Struktura musi być
  `gh-data/graph-cache/edges,nodes,...`.
- **„Nie można połączyć się z GraphHopperem"** w aplikacji → GraphHopper jeszcze wstaje
  albo się nie podniósł; sprawdź jego logi.
- **Błąd zgodności grafu przy starcie** → obraz `bikeroutes-graphhopper` nie pasuje do grafu.
  Użyj obrazu zbudowanego z aktualnego repo (`scripts\build-images.ps1`) — ma przypięty digest.
- **Powolne generowanie** (0.3 CPU) → podbij `cpus: 0.5` w stacku; RAM zostaje mały.
- **`Not a GraphHopper file /data/default-gh/properties`** → obraz `bikeroutes-graphhopper`
  został zbudowany przed poprawką `-o` i szuka grafu w `default-gh`, a nie w `graph-cache`.
  Szybkie obejście: w `gh-data` usuń uszkodzony `default-gh` i zmień nazwę `graph-cache` → `default-gh`.
  Docelowo: przebuduj obraz (ma już `-o /data/graph-cache`) i zostaw katalog `graph-cache`.
