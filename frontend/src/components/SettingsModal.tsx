import { useState } from 'react';
import { AppConfig } from '../api';

interface Props {
  config: AppConfig;
  onSave: (cfg: AppConfig) => void;
  onClose: () => void;
  saving: boolean;
}

export default function SettingsModal({ config, onSave, onClose, saving }: Props) {
  const [draft, setDraft] = useState<AppConfig>(config);

  const set = (patch: Partial<AppConfig>) => setDraft({ ...draft, ...patch });

  return (
    <div className="modal-backdrop" onClick={onClose}>
      <div className="modal" onClick={(e) => e.stopPropagation()}>
        <h2>⚙ Ustawienia</h2>

        <label className="field-label">
          Średnia prędkość (czas przejazdu): <strong>{draft.avgSpeedKmh} km/h</strong>
        </label>
        <input
          type="range"
          min={15}
          max={30}
          step={1}
          value={draft.avgSpeedKmh}
          onChange={(e) => set({ avgSpeedKmh: +e.target.value })}
        />

        <label className="field-label">Maksymalna długość trasy (km)</label>
        <input
          type="number"
          min={5}
          max={500}
          value={draft.maxDistanceKm}
          onChange={(e) => set({ maxDistanceKm: +e.target.value })}
        />

        <label className="field-label">
          Tolerancja długości pętli: <strong>±{Math.round(draft.loopTolerance * 100)}%</strong>
        </label>
        <input
          type="range"
          min={5}
          max={50}
          step={1}
          value={Math.round(draft.loopTolerance * 100)}
          onChange={(e) => set({ loopTolerance: +e.target.value / 100 })}
        />

        <label className="field-label">Budżet czasu generowania pętli (s)</label>
        <input
          type="number"
          min={2}
          max={60}
          value={draft.loopBudgetSeconds}
          onChange={(e) => set({ loopBudgetSeconds: +e.target.value })}
        />

        <div className="modal-actions">
          <button className="btn" onClick={onClose} disabled={saving}>
            Anuluj
          </button>
          <button className="btn primary" onClick={() => onSave(draft)} disabled={saving}>
            {saving ? 'Zapisuję…' : 'Zapisz'}
          </button>
        </div>
      </div>
    </div>
  );
}
