import { useEffect } from 'react';
import {
  MapContainer,
  TileLayer,
  Marker,
  Polyline,
  CircleMarker,
  LayersControl,
  useMap,
  useMapEvents
} from 'react-leaflet';
import L from 'leaflet';
import markerIcon2x from 'leaflet/dist/images/marker-icon-2x.png';
import markerIcon from 'leaflet/dist/images/marker-icon.png';
import markerShadow from 'leaflet/dist/images/marker-shadow.png';
import { LatLng, Mode, SurfaceSegment } from '../types';
import { gradientSegments } from '../gradient';

// Naprawa domyślnych ikon Leaflet przy bundlowaniu (Vite).
L.Icon.Default.mergeOptions({
  iconRetinaUrl: markerIcon2x,
  iconUrl: markerIcon,
  shadowUrl: markerShadow
});

interface Props {
  start: LatLng | null;
  end: LatLng | null;
  mode: Mode;
  routeCoords: number[][] | null; // [lng, lat, ele]
  unpavedSegments: SurfaceSegment[];
  focus: LatLng | null;
  hoverPoint: LatLng | null; // punkt podświetlony z profilu wysokości
  colorByGradient: boolean; // koloruj trasę wg nachylenia (podjazdy)
  onMapClick: (lat: number, lng: number) => void;
}

function ClickHandler({ onMapClick }: { onMapClick: (lat: number, lng: number) => void }) {
  useMapEvents({
    click(e) {
      onMapClick(e.latlng.lat, e.latlng.lng);
    }
  });
  return null;
}

// Przelot mapy do wskazanego punktu (np. po pobraniu lokalizacji z przeglądarki).
function FocusHandler({ focus }: { focus: LatLng | null }) {
  const map = useMap();
  useEffect(() => {
    if (focus) map.flyTo([focus.lat, focus.lng], 13);
  }, [focus, map]);
  return null;
}

function FitBounds({ routeCoords }: { routeCoords: number[][] | null }) {
  const map = useMap();
  useEffect(() => {
    if (!routeCoords || routeCoords.length === 0) return;
    const latlngs = routeCoords.map((c) => [c[1], c[0]] as [number, number]);
    map.fitBounds(L.latLngBounds(latlngs), { padding: [40, 40] });
  }, [routeCoords, map]);
  return null;
}

export default function MapView({
  start,
  end,
  mode,
  routeCoords,
  unpavedSegments,
  focus,
  hoverPoint,
  colorByGradient,
  onMapClick
}: Props) {
  const line: [number, number][] = routeCoords ? routeCoords.map((c) => [c[1], c[0]]) : [];
  const gradeSegs = colorByGradient && routeCoords ? gradientSegments(routeCoords) : [];

  const unpavedLines: [number, number][][] =
    routeCoords && unpavedSegments.length > 0
      ? unpavedSegments.map((s) =>
          routeCoords.slice(s.from, s.to + 1).map((c) => [c[1], c[0]] as [number, number])
        )
      : [];

  return (
    <MapContainer center={[52.07, 19.48]} zoom={6} className="map">
      <LayersControl position="topright">
        <LayersControl.BaseLayer checked name="Drogowa (OSM)">
          <TileLayer
            attribution='&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>'
            url="https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png"
          />
        </LayersControl.BaseLayer>
        <LayersControl.BaseLayer name="Satelita">
          <TileLayer
            attribution='Tiles &copy; Esri &mdash; Source: Esri, Maxar, Earthstar Geographics'
            url="https://server.arcgisonline.com/ArcGIS/rest/services/World_Imagery/MapServer/tile/{z}/{y}/{x}"
            maxZoom={19}
          />
        </LayersControl.BaseLayer>
        <LayersControl.BaseLayer name="Rowerowa (CyclOSM)">
          <TileLayer
            attribution='&copy; <a href="https://www.cyclosm.org/">CyclOSM</a> | &copy; OpenStreetMap'
            url="https://{s}.tile-cyclosm.openstreetmap.fr/cyclosm/{z}/{x}/{y}.png"
          />
        </LayersControl.BaseLayer>
      </LayersControl>

      <ClickHandler onMapClick={onMapClick} />
      <FocusHandler focus={focus} />
      <FitBounds routeCoords={routeCoords} />

      {start && <Marker position={[start.lat, start.lng]} />}
      {mode === 'ptp' && end && <Marker position={[end.lat, end.lng]} />}

      {colorByGradient
        ? gradeSegs.map((seg, i) => (
            <Polyline key={i} positions={seg.positions} pathOptions={{ color: seg.color, weight: 6, opacity: 0.95 }} />
          ))
        : line.length > 0 && (
            <Polyline positions={line} pathOptions={{ color: '#e8590c', weight: 5, opacity: 0.85 }} />
          )}

      {/* Odcinki o niepożądanej nawierzchni — czerwona przerywana linia na wierzchu */}
      {unpavedLines.map((seg, i) => (
        <Polyline
          key={i}
          positions={seg}
          pathOptions={{ color: '#c92a2a', weight: 6, opacity: 0.9, dashArray: '4 8' }}
        />
      ))}

      {/* Znacznik punktu wskazanego na profilu wysokości */}
      {hoverPoint && (
        <CircleMarker
          center={[hoverPoint.lat, hoverPoint.lng]}
          radius={7}
          pathOptions={{ color: '#ffffff', weight: 2, fillColor: '#1971c2', fillOpacity: 1 }}
        />
      )}
    </MapContainer>
  );
}
