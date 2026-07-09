import { GenerateRequest, RouteCandidate, SavedRoute } from './types';

const base = '/api/routes';

async function readError(res: Response, fallback: string): Promise<string> {
  try {
    const body = await res.json();
    return body?.error ?? fallback;
  } catch {
    return fallback;
  }
}

export async function generateRoutes(req: GenerateRequest): Promise<RouteCandidate[]> {
  const res = await fetch(`${base}/generate`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(req)
  });
  if (!res.ok) throw new Error(await readError(res, 'Błąd generowania trasy'));
  return res.json();
}

export async function listRoutes(): Promise<SavedRoute[]> {
  const res = await fetch(base);
  if (!res.ok) throw new Error('Nie udało się pobrać zapisanych tras');
  return res.json();
}

export async function getRoute(id: number): Promise<SavedRoute> {
  const res = await fetch(`${base}/${id}`);
  if (!res.ok) throw new Error('Nie udało się pobrać trasy');
  return res.json();
}

export interface SavePayload {
  name: string;
  mode: string;
  route: RouteCandidate;
  hilliness: number;
  avoidUnpaved: boolean;
}

export async function saveRoute(payload: SavePayload): Promise<{ id: number }> {
  const res = await fetch(base, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload)
  });
  if (!res.ok) throw new Error(await readError(res, 'Nie udało się zapisać trasy'));
  return res.json();
}

export async function deleteRoute(id: number): Promise<void> {
  const res = await fetch(`${base}/${id}`, { method: 'DELETE' });
  if (!res.ok) throw new Error('Nie udało się usunąć trasy');
}

export function gpxUrl(id: number): string {
  return `${base}/${id}/gpx`;
}

export interface AppConfig {
  maxDistanceKm: number;
  loopTolerance: number;
  loopBudgetSeconds: number;
  avgSpeedKmh: number;
}

export async function getConfig(): Promise<AppConfig> {
  const res = await fetch('/api/config');
  if (!res.ok) throw new Error('Nie udało się pobrać konfiguracji');
  return res.json();
}

export async function updateConfig(cfg: AppConfig): Promise<AppConfig> {
  const res = await fetch('/api/config', {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(cfg)
  });
  if (!res.ok) throw new Error('Nie udało się zapisać ustawień');
  return res.json();
}
