import { SavedRoute } from '../types';
import { gpxUrl } from '../api';
import { formatDuration } from './ControlPanel';

interface Props {
  routes: SavedRoute[];
  onLoad: (id: number) => void;
  onDelete: (id: number) => void;
}

const MODE_LABELS: Record<string, string> = {
  loop: 'Pętla',
  outback: 'Tam i z powrotem',
  ptp: 'Start → meta'
};

export default function SavedRoutes({ routes, onLoad, onDelete }: Props) {
  return (
    <div className="saved">
      <h2>Zapisane trasy ({routes.length})</h2>
      {routes.length === 0 && <p className="muted small">Brak zapisanych tras.</p>}
      <ul>
        {routes.map((r) => (
          <li key={r.id} className="saved-item">
            <button className="saved-main" onClick={() => onLoad(r.id)} title="Wczytaj na mapę">
              <span className="saved-name">{r.name}</span>
              <span className="saved-stats">
                {MODE_LABELS[r.mode] ?? r.mode} · {r.distanceKm} km · ↑{r.ascentM} m ·{' '}
                {formatDuration(r.durationMin)}
              </span>
            </button>
            <div className="saved-actions">
              <a className="icon-btn" href={gpxUrl(r.id)} title="Pobierz GPX">
                GPX
              </a>
              <button className="icon-btn danger" onClick={() => onDelete(r.id)} title="Usuń">
                🗑
              </button>
            </div>
          </li>
        ))}
      </ul>
    </div>
  );
}
