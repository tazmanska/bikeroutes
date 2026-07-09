import { LatLng, Mode, RouteCandidate } from '../types';

export interface Params {
  mode: Mode;
  distanceKm: number;
  hilliness: number;
  avoidUnpaved: boolean;
  returnWithWind: boolean;
}

interface Props {
  params: Params;
  setParams: (p: Params) => void;
  maxDistanceKm: number;
  start: LatLng | null;
  end: LatLng | null;
  clickTarget: 'start' | 'end';
  setClickTarget: (t: 'start' | 'end') => void;
  candidates: RouteCandidate[];
  selectedIndex: number;
  setSelectedIndex: (i: number) => void;
  loading: boolean;
  locating: boolean;
  error: string | null;
  onGenerate: () => void;
  onSave: () => void;
  onUseMyLocation: () => void;
  onOpenSettings: () => void;
}

const MODE_LABELS: Record<Mode, string> = {
  loop: 'Pętla',
  outback: 'Tam i z powrotem',
  ptp: 'Start → meta'
};

function hillinessLabel(h: number): string {
  if (h < 20) return 'maksymalnie płasko';
  if (h < 45) return 'raczej płasko';
  if (h <= 55) return 'neutralnie';
  if (h < 80) return 'raczej górzysto';
  return 'maksymalnie górzysto';
}

export default function ControlPanel(props: Props) {
  const { params, setParams, maxDistanceKm, start, end, clickTarget, setClickTarget } = props;
  const { candidates, selectedIndex, setSelectedIndex, loading, locating, error } = props;
  const { onGenerate, onSave, onUseMyLocation, onOpenSettings } = props;

  const update = (patch: Partial<Params>) => setParams({ ...params, ...patch });
  const canGenerate =
    !!start && !loading && (params.mode !== 'ptp' || !!end);

  return (
    <div className="panel">
      <div className="panel-header">
        <h1>🚴 BikeRoutes</h1>
        <button className="icon-btn" onClick={onOpenSettings} title="Ustawienia">
          ⚙
        </button>
      </div>
      <p className="muted small">Generator tras dla roweru szosowego</p>

      <section>
        <label className="field-label">Tryb trasy</label>
        <div className="mode-tabs">
          {(Object.keys(MODE_LABELS) as Mode[]).map((m) => (
            <button
              key={m}
              className={params.mode === m ? 'tab active' : 'tab'}
              onClick={() => update({ mode: m })}
            >
              {MODE_LABELS[m]}
            </button>
          ))}
        </div>
      </section>

      <section>
        <label className="field-label">
          Punkt startu {start ? '✅' : '— kliknij na mapie'}
        </label>
        {start && (
          <div className="coords">
            {start.lat.toFixed(5)}, {start.lng.toFixed(5)}
          </div>
        )}
        <button className="btn" disabled={locating} onClick={onUseMyLocation}>
          {locating ? '📍 Ustalam pozycję…' : '📍 Użyj mojej lokalizacji'}
        </button>

        {params.mode === 'ptp' && (
          <>
            <div className="click-target">
              <button
                className={clickTarget === 'start' ? 'chip active' : 'chip'}
                onClick={() => setClickTarget('start')}
              >
                Ustaw start
              </button>
              <button
                className={clickTarget === 'end' ? 'chip active' : 'chip'}
                onClick={() => setClickTarget('end')}
              >
                Ustaw metę
              </button>
            </div>
            <label className="field-label">Meta {end ? '✅' : '— kliknij na mapie'}</label>
            {end && (
              <div className="coords">
                {end.lat.toFixed(5)}, {end.lng.toFixed(5)}
              </div>
            )}
          </>
        )}
      </section>

      {params.mode !== 'ptp' && (
        <section>
          <label className="field-label">
            Długość: <strong>{params.distanceKm} km</strong>
          </label>
          <input
            type="range"
            min={10}
            max={maxDistanceKm}
            step={5}
            value={params.distanceKm}
            onChange={(e) => update({ distanceKm: +e.target.value })}
          />
        </section>
      )}

      <section>
        <label className="field-label">
          Profil: <strong>{hillinessLabel(params.hilliness)}</strong>
        </label>
        <input
          type="range"
          min={0}
          max={100}
          step={5}
          value={params.hilliness}
          onChange={(e) => update({ hilliness: +e.target.value })}
        />
        <div className="range-ends">
          <span>płasko</span>
          <span>górzysto</span>
        </div>
      </section>

      <section>
        <label className="checkbox">
          <input
            type="checkbox"
            checked={params.avoidUnpaved}
            onChange={(e) => update({ avoidUnpaved: e.target.checked })}
          />
          Unikaj nawierzchni nieutwardzonych (szosa)
        </label>

        {params.mode === 'outback' && (
          <label className="checkbox">
            <input
              type="checkbox"
              checked={params.returnWithWind}
              onChange={(e) => update({ returnWithWind: e.target.checked })}
            />
            🌬 Powrót z wiatrem (wyjazd pod wiatr)
          </label>
        )}
      </section>

      <button className="btn primary" disabled={!canGenerate} onClick={onGenerate}>
        {loading ? 'Generuję…' : 'Generuj trasę'}
      </button>

      {error && <div className="error">{error}</div>}

      {candidates.length > 0 && (
        <section className="candidates">
          <label className="field-label">
            Warianty ({candidates.length}) — wybierz
          </label>
          {candidates.map((c, i) => (
            <button
              key={i}
              className={i === selectedIndex ? 'candidate active' : 'candidate'}
              onClick={() => setSelectedIndex(i)}
            >
              <span className="cand-title">Wariant {i + 1}</span>
              <span className="cand-stats">
                {c.distanceKm} km · ↑{c.ascentM} m · {formatDuration(c.durationMin)}
              </span>
            </button>
          ))}
          <button className="btn" disabled={loading} onClick={onGenerate}>
            🔀 Generuj inne warianty
          </button>
          <button className="btn primary" onClick={onSave}>
            💾 Zapisz wybrany wariant
          </button>
        </section>
      )}
    </div>
  );
}

export function formatDuration(min: number): string {
  const h = Math.floor(min / 60);
  const m = min % 60;
  return h > 0 ? `${h} h ${m} min` : `${m} min`;
}
