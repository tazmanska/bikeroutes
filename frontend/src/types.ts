export type Mode = 'loop' | 'outback' | 'ptp';

export interface WindInfo {
  speedKmh: number;
  directionDeg: number;
  fromCardinal: string;
}

export interface SurfaceSegment {
  surface: string;
  from: number;
  to: number;
  km: number;
}

export interface RouteCandidate {
  distanceKm: number;
  ascentM: number;
  descentM: number;
  durationMin: number;
  coordinates: number[][]; // [lng, lat, ele]
  seed: number | null;
  unpavedKm: number;
  unpavedSegments: SurfaceSegment[];
  wind: WindInfo | null;
}

export interface SavedRoute extends RouteCandidate {
  id: number;
  name: string;
  mode: Mode;
  createdAt: string;
  hilliness: number;
  avoidUnpaved: boolean;
}

export interface GenerateRequest {
  mode: Mode;
  startLat: number;
  startLng: number;
  endLat?: number | null;
  endLng?: number | null;
  distanceKm: number;
  hilliness: number;
  avoidUnpaved: boolean;
  bearing?: number | null;
  candidates?: number;
  excludeSeeds?: number[];
  returnWithWind?: boolean;
}

export type LatLng = { lat: number; lng: number };
