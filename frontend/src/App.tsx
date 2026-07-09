import { useEffect, useState } from 'react';
import MapView from './components/MapView';
import ControlPanel, { Params } from './components/ControlPanel';
import ElevationChart from './components/ElevationChart';
import SavedRoutes from './components/SavedRoutes';
import SettingsModal from './components/SettingsModal';
import {
  AppConfig,
  deleteRoute,
  generateRoutes,
  getConfig,
  getRoute,
  listRoutes,
  saveRoute,
  updateConfig
} from './api';
import { LatLng, RouteCandidate, SavedRoute, SurfaceSegment } from './types';

const UI_STORAGE_KEY = 'bikeroutes.ui';

const DEFAULT_PARAMS: Params = {
  mode: 'loop',
  distanceKm: 30,
  hilliness: 50,
  avoidUnpaved: true,
  returnWithWind: false
};

interface PersistedUi {
  params?: Partial<Params>;
  start?: LatLng | null;
  end?: LatLng | null;
  colorByGradient?: boolean;
}

function loadUi(): PersistedUi {
  try {
    const raw = localStorage.getItem(UI_STORAGE_KEY);
    return raw ? (JSON.parse(raw) as PersistedUi) : {};
  } catch {
    return {};
  }
}

const initialUi = loadUi();

export default function App() {
  const [params, setParams] = useState<Params>({ ...DEFAULT_PARAMS, ...(initialUi.params ?? {}) });
  const [config, setConfig] = useState<AppConfig>({
    maxDistanceKm: 50,
    loopTolerance: 0.1,
    loopBudgetSeconds: 10,
    avgSpeedKmh: 22
  });
  const [showSettings, setShowSettings] = useState(false);
  const [savingSettings, setSavingSettings] = useState(false);

  const [start, setStart] = useState<LatLng | null>(initialUi.start ?? null);
  const [end, setEnd] = useState<LatLng | null>(initialUi.end ?? null);
  const [clickTarget, setClickTarget] = useState<'start' | 'end'>('start');

  const [candidates, setCandidates] = useState<RouteCandidate[]>([]);
  const [selectedIndex, setSelectedIndex] = useState(0);
  const [usedSeeds, setUsedSeeds] = useState<number[]>([]);
  const [loading, setLoading] = useState(false);
  const [locating, setLocating] = useState(false);
  const [focus, setFocus] = useState<LatLng | null>(initialUi.start ?? null);
  const [hoverPoint, setHoverPoint] = useState<LatLng | null>(null);
  const [colorByGradient, setColorByGradient] = useState(initialUi.colorByGradient ?? false);
  const [error, setError] = useState<string | null>(null);

  const [saved, setSaved] = useState<SavedRoute[]>([]);

  useEffect(() => {
    refreshSaved();
    getConfig()
      .then((c) => {
        setConfig(c);
        setParams((p) => ({ ...p, distanceKm: Math.min(p.distanceKm, c.maxDistanceKm) }));
      })
      .catch(() => {
        /* zostaw domyślne ustawienia */
      });
  }, []);

  // Zapamiętaj ostatnie ustawienia formularza (start, meta, tryb, długość...) między sesjami.
  useEffect(() => {
    const ui: PersistedUi = { params, start, end, colorByGradient };
    try {
      localStorage.setItem(UI_STORAGE_KEY, JSON.stringify(ui));
    } catch {
      /* np. tryb prywatny — po prostu nie zapisujemy */
    }
  }, [params, start, end, colorByGradient]);

  async function handleSaveSettings(next: AppConfig) {
    setSavingSettings(true);
    try {
      const saved = await updateConfig(next);
      setConfig(saved);
      setParams((p) => ({ ...p, distanceKm: Math.min(p.distanceKm, saved.maxDistanceKm) }));
      setShowSettings(false);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Nie udało się zapisać ustawień');
    } finally {
      setSavingSettings(false);
    }
  }

  function reverseSelected() {
    setCandidates((prev) =>
      prev.map((c, i) => (i === selectedIndex ? reverseCandidate(c) : c))
    );
    setHoverPoint(null);
  }

  async function refreshSaved() {
    try {
      setSaved(await listRoutes());
    } catch (e) {
      console.error(e);
    }
  }

  // Zmiana parametrów lub punktów = nowy kontekst → zacznij historię wariantów od nowa.
  function updateParams(p: Params) {
    setParams(p);
    setUsedSeeds([]);
  }

  function handleMapClick(lat: number, lng: number) {
    if (params.mode === 'ptp' && clickTarget === 'end') {
      setEnd({ lat, lng });
    } else {
      setStart({ lat, lng });
    }
    setUsedSeeds([]);
  }

  function handleUseMyLocation() {
    if (!('geolocation' in navigator)) {
      setError('Przeglądarka nie obsługuje geolokalizacji.');
      return;
    }
    setLocating(true);
    setError(null);
    navigator.geolocation.getCurrentPosition(
      (pos) => {
        const { latitude, longitude } = pos.coords;
        setStart({ lat: latitude, lng: longitude });
        setUsedSeeds([]);
        setFocus({ lat: latitude, lng: longitude });
        setLocating(false);
      },
      (err) => {
        setError(`Nie udało się pobrać lokalizacji: ${err.message} (wymaga HTTPS lub localhost).`);
        setLocating(false);
      },
      { enableHighAccuracy: true, timeout: 10000 }
    );
  }

  async function handleGenerate() {
    if (!start) return;
    setLoading(true);
    setError(null);
    try {
      const result = await generateRoutes({
        mode: params.mode,
        startLat: start.lat,
        startLng: start.lng,
        endLat: end?.lat ?? null,
        endLng: end?.lng ?? null,
        distanceKm: params.distanceKm,
        hilliness: params.hilliness,
        avoidUnpaved: params.avoidUnpaved,
        returnWithWind: params.returnWithWind,
        candidates: 3,
        excludeSeeds: usedSeeds
      });
      setCandidates(result);
      setSelectedIndex(0);
      setHoverPoint(null);
      // Zapamiętaj pokazane warianty, by kolejne generowanie dało nowe, nie powtarzające się trasy.
      const newSeeds = result.map((r) => r.seed).filter((s): s is number => s != null);
      setUsedSeeds((prev) => [...prev, ...newSeeds]);
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Nieznany błąd');
    } finally {
      setLoading(false);
    }
  }

  async function handleSave() {
    const route = candidates[selectedIndex];
    if (!route) return;
    const name = window.prompt('Nazwa trasy:', defaultName(route));
    if (!name) return;
    try {
      await saveRoute({
        name,
        mode: params.mode,
        route,
        hilliness: params.hilliness,
        avoidUnpaved: params.avoidUnpaved
      });
      await refreshSaved();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Nie udało się zapisać');
    }
  }

  async function handleLoad(id: number) {
    try {
      const r = await getRoute(id);
      const candidate: RouteCandidate = {
        distanceKm: r.distanceKm,
        ascentM: r.ascentM,
        descentM: r.descentM,
        durationMin: r.durationMin,
        coordinates: r.coordinates,
        seed: r.seed ?? null,
        unpavedKm: r.unpavedKm ?? 0,
        unpavedSegments: r.unpavedSegments ?? [],
        wind: r.wind ?? null
      };
      setCandidates([candidate]);
      setSelectedIndex(0);
      setUsedSeeds([]);
      setHoverPoint(null);
      if (r.coordinates.length > 0) {
        const first = r.coordinates[0];
        setStart({ lat: first[1], lng: first[0] });
      }
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Nie udało się wczytać trasy');
    }
  }

  async function handleDelete(id: number) {
    if (!window.confirm('Usunąć tę trasę?')) return;
    try {
      await deleteRoute(id);
      await refreshSaved();
    } catch (e) {
      setError(e instanceof Error ? e.message : 'Nie udało się usunąć');
    }
  }

  const selected = candidates[selectedIndex] ?? null;

  return (
    <div className="layout">
      <aside className="sidebar">
        <ControlPanel
          params={params}
          setParams={updateParams}
          maxDistanceKm={config.maxDistanceKm}
          onOpenSettings={() => setShowSettings(true)}
          start={start}
          end={end}
          clickTarget={clickTarget}
          setClickTarget={setClickTarget}
          candidates={candidates}
          selectedIndex={selectedIndex}
          setSelectedIndex={(i) => {
            setSelectedIndex(i);
            setHoverPoint(null);
          }}
          loading={loading}
          locating={locating}
          error={error}
          onGenerate={handleGenerate}
          onSave={handleSave}
          onUseMyLocation={handleUseMyLocation}
        />
        <SavedRoutes routes={saved} onLoad={handleLoad} onDelete={handleDelete} />
      </aside>

      <main className="main">
        <MapView
          start={start}
          end={end}
          mode={params.mode}
          routeCoords={selected?.coordinates ?? null}
          unpavedSegments={selected?.unpavedSegments ?? []}
          focus={focus}
          hoverPoint={hoverPoint}
          colorByGradient={colorByGradient}
          onMapClick={handleMapClick}
        />
        {selected && (
          <div className="elevation-panel">
            <div className="stats-row">
              <span>📏 {selected.distanceKm} km</span>
              <span>⛰ ↑{selected.ascentM} m / ↓{selected.descentM} m</span>
              <span>⏱ {Math.floor(selected.durationMin / 60)} h {selected.durationMin % 60} min</span>
              {selected.wind && (
                <span title="Aktualny wiatr w punkcie startu">
                  🌬 {selected.wind.speedKmh} km/h z {selected.wind.fromCardinal}
                </span>
              )}
            </div>
            {selected.unpavedKm > 0 ? (
              <div className="surface-warning">
                ⚠ Nawierzchnia nieutwardzona: <strong>{selected.unpavedKm} km</strong>{' '}
                ({Math.round((selected.unpavedKm / selected.distanceKm) * 100)}%) — zaznaczona na czerwono.{' '}
                {summarizeSurfaces(selected.unpavedSegments)}
              </div>
            ) : (
              <div className="surface-ok">✅ Cała trasa na nawierzchni utwardzonej.</div>
            )}

            <div className="grad-row">
              <label className="checkbox">
                <input
                  type="checkbox"
                  checked={colorByGradient}
                  onChange={(e) => setColorByGradient(e.target.checked)}
                />
                🎨 Podjazdy (kolor = nachylenie)
              </label>
              <button className="mini-btn" onClick={reverseSelected}>
                🔄 Odwróć trasę
              </button>
            </div>
            {colorByGradient && <GradientLegend />}

            <ElevationChart
              coordinates={selected.coordinates}
              onHover={(pt) => setHoverPoint(pt ? { lat: pt[1], lng: pt[0] } : null)}
            />
          </div>
        )}
      </main>

      {showSettings && (
        <SettingsModal
          config={config}
          onSave={handleSaveSettings}
          onClose={() => setShowSettings(false)}
          saving={savingSettings}
        />
      )}
    </div>
  );
}

// Odwraca trasę: geometria, przewyższenie/spadek (zamiana) i indeksy odcinków nieutwardzonych.
function reverseCandidate(c: RouteCandidate): RouteCandidate {
  const n = c.coordinates.length;
  return {
    ...c,
    coordinates: [...c.coordinates].reverse(),
    ascentM: c.descentM,
    descentM: c.ascentM,
    unpavedSegments: c.unpavedSegments.map((s) => ({
      ...s,
      from: n - 1 - s.to,
      to: n - 1 - s.from
    }))
  };
}

function defaultName(route: RouteCandidate): string {
  const date = new Date().toLocaleDateString('pl-PL');
  return `Trasa ${route.distanceKm} km (${date})`;
}

const GRADES = [
  { c: '#4dabf7', l: 'zjazd' },
  { c: '#37b24d', l: '0–3%' },
  { c: '#f59f00', l: '3–6%' },
  { c: '#f76707', l: '6–9%' },
  { c: '#e03131', l: '9–12%' },
  { c: '#a61e4d', l: '>12%' }
];

function GradientLegend() {
  return (
    <div className="grad-legend">
      {GRADES.map((g) => (
        <span key={g.l} className="grad-item">
          <span className="grad-swatch" style={{ background: g.c }} />
          {g.l}
        </span>
      ))}
    </div>
  );
}

function summarizeSurfaces(segments: SurfaceSegment[]): string {
  const byType = new Map<string, number>();
  for (const s of segments) byType.set(s.surface, (byType.get(s.surface) ?? 0) + s.km);
  return [...byType.entries()]
    .sort((a, b) => b[1] - a[1])
    .map(([surface, km]) => `${surface} ${km.toFixed(1)} km`)
    .join(', ');
}
