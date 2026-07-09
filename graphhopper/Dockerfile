# Obraz GraphHoppera z wbudowaną konfiguracją BikeRoutes.
# Dzięki temu w Portainer wystarczy zaimportować gotowy obraz — bez montowania configu.
# Wersja PRZYPIĘTA (digest) — dzięki temu prebudowany graf zawsze pasuje do obrazu.
FROM israelhikingmap/graphhopper@sha256:3e79eb33862028cfc58f9d6c162630b68638d6aad790b5a698c854dbbaa7fe32

# Konfiguracja trafia poza /data (które jest wolumenem na mapę + cache grafu).
COPY config.yml /config/config.yml

# Pamięć JVM. NIE ustawiamy -Xms (sztywnej rezerwacji), by nie zabić startu na NAS-ie z małym RAM.
# Dostrój -Xmx do wielkości mapy i RAM-u: region/województwo ~1.5–2 GB, cała Polska ~6–8 GB.
ENV JAVA_OPTS="-Xmx3g"

# -o wymusza lokalizację grafu na /data/graph-cache (inaczej skrypt użyłby /data/default-gh).
ENTRYPOINT ["./graphhopper.sh", "-c", "/config/config.yml", "-o", "/data/graph-cache"]
