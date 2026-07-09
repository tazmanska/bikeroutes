// Wspólna logika nachylenia — używana przez mapę (kolorowanie) i wykres (tooltip),
// żeby oba liczyły nachylenie identycznie.

export function haversineM(a: number[], b: number[]): number {
  const R = 6371000;
  const toRad = (d: number) => (d * Math.PI) / 180;
  const dLat = toRad(b[1] - a[1]);
  const dLng = toRad(b[0] - a[0]);
  const lat1 = toRad(a[1]);
  const lat2 = toRad(b[1]);
  const h = Math.sin(dLat / 2) ** 2 + Math.cos(lat1) * Math.cos(lat2) * Math.sin(dLng / 2) ** 2;
  return 2 * R * Math.asin(Math.sqrt(h));
}

// Kolor odcinka wg nachylenia (%) — dodatnie = podjazd.
export function gradeColor(pct: number): string {
  if (pct < 0) return '#4dabf7'; // zjazd
  if (pct < 3) return '#37b24d'; // łagodnie
  if (pct < 6) return '#f59f00';
  if (pct < 9) return '#f76707';
  if (pct < 12) return '#e03131';
  return '#a61e4d'; // bardzo stromo
}

// Nachylenie (%) na każdy punkt, wygładzone w oknie ~windowM metrów (patrząc do przodu).
export function pointGrades(coords: number[][], windowM = 60): number[] {
  const n = coords.length;
  if (n < 2 || coords[0].length < 3) return new Array(n).fill(0);

  const cum = [0];
  for (let i = 1; i < n; i++) cum[i] = cum[i - 1] + haversineM(coords[i - 1], coords[i]);

  const grades = new Array<number>(n).fill(0);
  for (let i = 0; i < n - 1; i++) {
    let j = i + 1;
    while (j < n - 1 && cum[j] - cum[i] < windowM) j++;
    const d = cum[j] - cum[i];
    grades[i] = d > 1 ? ((coords[j][2] - coords[i][2]) / d) * 100 : 0;
  }
  grades[n - 1] = grades[n - 2] ?? 0;
  return grades;
}

// Dzieli trasę na odcinki pokolorowane wg nachylenia; scala sąsiednie o tym samym kolorze.
export function gradientSegments(coords: number[][]): { positions: [number, number][]; color: string }[] {
  if (coords.length < 2 || coords[0].length < 3) {
    return coords.length >= 2
      ? [{ positions: coords.map((c) => [c[1], c[0]] as [number, number]), color: '#e8590c' }]
      : [];
  }

  const grades = pointGrades(coords);
  const segments: { positions: [number, number][]; color: string }[] = [];
  let curColor = '';
  let cur: [number, number][] = [];

  for (let i = 0; i < coords.length - 1; i++) {
    const color = gradeColor(grades[i]);
    if (color !== curColor) {
      if (cur.length) segments.push({ positions: cur, color: curColor });
      cur = [[coords[i][1], coords[i][0]]];
      curColor = color;
    }
    cur.push([coords[i + 1][1], coords[i + 1][0]]);
  }
  if (cur.length) segments.push({ positions: cur, color: curColor });
  return segments;
}
