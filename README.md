# 🚴 BikeRoutes

Aplikacja WWW do generowania tras dla **roweru szosowego** w oparciu o samodzielnie hostowany
**GraphHopper**. Wskazujesz start (i opcjonalnie metę) na mapie, ustawiasz długość, tryb
(pętla / tam i z powrotem / A→B) oraz charakter (płasko ↔ górzysto), a aplikacja generuje trasę,
pokazuje ją na mapie z profilem wysokości, pozwala zapisać i wyeksportować do **GPX**.

## Stos

| Warstwa    | Technologia                                        |
|------------|----------------------------------------------------|
| Routing    | GraphHopper (profil `racingbike`, custom models)   |
| Backend    | ASP.NET Core (.NET 10, C#) + SQLite                 |
| Frontend   | React + Vite + TypeScript + Leaflet + Recharts     |
| Deployment | Docker Compose (2 kontenery, jeden stack)          |

## Architektura

```
docker-compose:
  graphhopper (Java)  ──8989── app (ASP.NET Core: API + SQLite + React SPA) ──8200── przeglądarka
```

- **graphhopper** — importuje mapę Polski, udostępnia routing (round_trip, custom models, elevation).
- **app** — backend .NET buduje zapytania do GraphHoppera, zapisuje trasy w SQLite, eksportuje GPX
  i serwuje zbudowany frontend React.

## Wymagania wstępne

1. Docker + Docker Compose (na Synology: **Container Manager**).
2. Plik mapy Polski z Geofabrik:
   ```
   https://download.geofabrik.de/europe/poland-latest.osm.pbf   (~1.8 GB)
   ```
   Pobierz go i umieść jako `graphhopper/data/poland-latest.osm.pbf`.
3. ~4–6 GB RAM dla kontenera GraphHopper przy imporcie mapy Polski.

## Uruchomienie (Docker)

```bash
# 1. Umieść mapę:
#    graphhopper/data/poland-latest.osm.pbf

# 2. Zbuduj i uruchom cały stack:
docker compose up -d --build

# 3. Pierwszy start GraphHoppera importuje mapę (kilka–kilkanaście minut).
#    Podgląd postępu:
docker compose logs -f graphhopper

# 4. Gdy GraphHopper wstanie (healthcheck OK), aplikacja jest dostępna:
#    http://<host>:8200
```

Baza zapisanych tras trafia do `./app-data/bikeroutes.db`, a cache grafu GraphHoppera do
`./graphhopper/data/graph-cache` (kolejne starty są już szybkie).

## Wdrożenie na Synology

1. Skopiuj repozytorium na NAS (np. do `/volume1/docker/bikeroutes`).
2. Wgraj `poland-latest.osm.pbf` do `graphhopper/data/`.
3. W **Container Manager → Projekt** wskaż `docker-compose.yml` i uruchom
   (lub z SSH: `docker compose up -d --build`).
4. (Opcjonalnie) Wystaw aplikację przez **Reverse Proxy** Synology z certyfikatem HTTPS,
   kierując na `localhost:8200`.
5. (Opcjonalnie, jeśli wystawiasz na świat) dodaj prostą ochronę hasłem w Reverse Proxy /
   przed aplikacją.

> **Pamięć:** dostrój `JAVA_OPTS=-Xmx4g -Xms4g` w `docker-compose.yml` do RAM-u NAS-a.

## Pamięć / RAM (ważne dla NAS-a)

Na słabym NAS-ie kontener potrafi „zabić" system, bo **najcięższy jest jednorazowy import mapy**
(zwłaszcza z landmarkami LM), a bez limitów zjada cały RAM/CPU. Ten projekt jest już skonfigurowany
pod NAS:

- **LM wyłączone domyślnie** w [graphhopper/config.yml](graphhopper/config.yml) (główne źródło zużycia).
- **Twarde limity** `mem_limit: 1800m` i `cpus: 1.5` w compose/stacku (chronią DSM).
- **Bez `-Xms`** (nie rezerwujemy pamięci sztywno) — tylko `-Xmx1500m`.

Zweryfikowane liczby (region **podkarpackie**, bez LM, MMAP):

| Operacja                                   | Limity              | Realne zużycie |
|--------------------------------------------|---------------------|----------------|
| Import na NAS-ie                           | `mem 1800m` `-Xmx1500m` | mieści się w 1.8 GB |
| Serwowanie (gotowy graf)                  | `-Xmx1g`            | **~220 MB**    |
| **Ultra-lekko** (gotowy graf, MMAP)       | `mem 512m` `cpus 0.3` `-Xmx350m` | **~140 MB**, trasa ~1 s |

Import zawsze jest najcięższy — w `512 MB / 0.3 CPU` się **nie** wykona (potrzeba ~1.5 GB i CPU).
W tak ciasnych limitach NAS może tylko **wczytywać gotowy graf** zbudowany wcześniej na PC (patrz niżej).
Gotowy „ultra-lekki" wariant limitów jest przygotowany (zakomentowany) w
[portainer-stack.yml](portainer-stack.yml).

**Wybierz jeden region** i zapisz go pod nazwą `poland-latest.osm.pbf` (bez zmian w configu):
```
https://download.geofabrik.de/europe/poland/podkarpackie-latest.osm.pbf
# inne: mazowieckie, malopolskie, slaskie, dolnoslaskie, pomorskie, wielkopolskie, ...
```

### Najlżej dla NAS-a: zbuduj graf na PC (opcjonalnie, zalecane dla słabego NAS-a)
Import to najcięższa część — wykonaj go na komputerze, a NAS niech tylko wczyta gotowy graf
(~220 MB, bez obciążenia CPU):
```bash
# 1) zapisz mapę jako graphhopper/data/poland-latest.osm.pbf, potem:
powershell -ExecutionPolicy Bypass -File scripts\prebuild-graph.ps1   # Windows
bash scripts/prebuild-graph.sh                                        # Linux/macOS
# 2) skopiuj graphhopper/data/graph-cache do gh-data na NAS-ie i wdróż stack
```

> Po podmianie mapy lub zmianie `config.yml`/`-Xmx` **usuń stary `graph-cache`** i uruchom ponownie —
> inaczej GraphHopper użyje starego grafu.

## Wdrożenie przez Portainer (gotowe obrazy)

Gdy nie chcesz budować obrazów na NAS-ie, zbuduj je na swoim komputerze i wgraj do Portainera.

```bash
# 1. Zbuduj obrazy i zapisz do plików .tar (katalog dist-images/):
powershell -ExecutionPolicy Bypass -File scripts\build-images.ps1   # Windows
bash scripts/build-images.sh                                        # Linux/macOS
```

Powstają dwa obrazy:
- `bikeroutes-app:latest` — aplikacja (API + SPA),
- `bikeroutes-graphhopper:latest` — GraphHopper z wbudowaną konfiguracją.

Następnie:
1. **Portainer → Images → Import** — wgraj `dist-images/bikeroutes-app.tar` oraz
   `dist-images/bikeroutes-graphhopper.tar`.
2. Na NAS-ie utwórz katalogi i wgraj mapę:
   ```
   /volume1/docker/bikeroutes/gh-data/poland-latest.osm.pbf
   /volume1/docker/bikeroutes/app-data/
   ```
   (dostosuj bazową ścieżkę w [portainer-stack.yml](portainer-stack.yml) do swojego udziału).
3. **Portainer → Stacks → Add stack** — wklej treść [portainer-stack.yml](portainer-stack.yml)
   i wdróż. Pierwszy start GraphHoppera zaimportuje mapę (kilka–kilkanaście minut).
4. Aplikacja: `http://<nas>:8200`.

## Rozwój lokalny (bez budowania obrazu)

Wymaga: .NET 10 SDK, Node 20, działającego GraphHoppera na `localhost:8989`.

```bash
# GraphHopper (osobno, np. przez docker compose up -d graphhopper z przekierowaniem portu 8989)

# Backend (terminal 1):
cd backend
dotnet run          # nasłuch http://localhost:8200, ASPNETCORE_ENVIRONMENT=Development

# Frontend (terminal 2):
cd frontend
npm install
npm run dev         # http://localhost:5173, /api proxowane na :8200
```

## Funkcjonalności

- **Trzy tryby:** pętla (`round_trip`), tam i z powrotem (azymut + ½ dystansu), start → meta.
- **Suwak górzystości** (płasko ↔ maks. górzysto) — custom model na `max_slope`; przy skrajnych
  ustawieniach kary sięgają ×0.1, więc trasy są tak płaskie/górzyste, jak pozwala sieć dróg.
- **Warianty dla każdego trybu** (do 3): pętla — różne ziarna, tam-i-z-powrotem — różne azymuty,
  A→B — `alternative_route`. Przycisk „Generuj inne warianty" daje nowe, nie powtarzające się trasy.
- **Ostrzeżenia o nawierzchni** — odcinki nieutwardzone/szorstkie są wykrywane (`details=surface`),
  podsumowane (km, %) i zaznaczone na mapie czerwoną przerywaną linią.
- **Powrót z wiatrem** (tryb tam-i-z-powrotem) — wyjazd pod wiatr, powrót z wiatrem; kierunek wiatru
  z darmowego [Open-Meteo](https://open-meteo.com/) (bez klucza API).
- **Przełączanie warstw mapy** — Drogowa (OSM), Satelita (Esri), Rowerowa (CyclOSM) — bez kluczy API.
- **Moja lokalizacja** — przycisk ustawia punkt startu z geolokalizacji przeglądarki (wymaga HTTPS
  lub localhost) i wyśrodkowuje mapę.
- **Preferencja szosy** — unikanie nawierzchni nieutwardzonych w routingu (`surface`, `road_class`).
- **Profil wysokości**, dystans, przewyższenie, szacowany czas.
- **Zapis tras** w SQLite i powrót do nich; usuwanie.
- **Eksport GPX** (z wysokościami) — import np. do Garmin Connect / Strava / Komoot.

## API (skrót)

| Metoda | Ścieżka                   | Opis                                  |
|--------|---------------------------|---------------------------------------|
| POST   | `/api/routes/generate`    | Generuje warianty trasy (bez zapisu)  |
| GET    | `/api/routes`             | Lista zapisanych tras                 |
| GET    | `/api/routes/{id}`        | Szczegóły trasy (z geometrią)         |
| POST   | `/api/routes`             | Zapis trasy                           |
| DELETE | `/api/routes/{id}`        | Usunięcie trasy                       |
| GET    | `/api/routes/{id}/gpx`    | Eksport GPX                           |

## Pomysły na dalszy rozwój

- POI po drodze (woda, kawiarnie) przez Overpass API.
- Bezpośredni upload do Strava/Komoot.
- Uwzględnienie wiatru także w pętli (nie tylko tam-i-z-powrotem).
- Zapamiętywanie ostrzeżeń o nawierzchni razem z zapisaną trasą.

## Uwagi

- **Długość pętli jest przybliżona.** Algorytm `round_trip` GraphHoppera traktuje zadany dystans
  jako cel orientacyjny — realna trasa bywa dłuższa, szczególnie przy silnych preferencjach
  (bardzo górzysto + unikanie nawierzchni) i w rzadkiej sieci dróg. W gęstej sieci (typowa Polska)
  wynik jest zwykle bliski celowi; generuje się 3 warianty, więc można wybrać najlepiej pasujący.
- Ostrzeżenie NuGet o `SQLitePCLRaw.lib.e_sqlite3` (tranzytywna zależność `Microsoft.Data.Sqlite`)
  można wyciszyć podbijając wersję paczki, gdy pojawi się poprawka. Nie wpływa na działanie.
# bikeroutes
