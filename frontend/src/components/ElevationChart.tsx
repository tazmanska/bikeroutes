import { useMemo } from 'react';
import { Area, AreaChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from 'recharts';
import { gradeColor, haversineM, pointGrades } from '../gradient';

interface Props {
  coordinates: number[][]; // [lng, lat, ele]
  onHover?: (point: number[] | null) => void; // punkt [lng, lat, ele] pod kursorem
}

interface Row {
  km: number;
  ele: number;
  grade: number;
}

function CustomTooltip({ active, payload }: { active?: boolean; payload?: { payload: Row }[] }) {
  if (!active || !payload?.length) return null;
  const d = payload[0].payload;
  const sign = d.grade > 0 ? '+' : '';
  return (
    <div className="chart-tip">
      <div className="tip-km">{d.km} km</div>
      <div>⛰ {d.ele} m n.p.m.</div>
      <div className="tip-grade">
        <span className="grad-swatch" style={{ background: gradeColor(d.grade) }} />
        {sign}
        {d.grade}% nachylenia
      </div>
    </div>
  );
}

export default function ElevationChart({ coordinates, onHover }: Props) {
  const data = useMemo<Row[]>(() => {
    if (coordinates.length === 0 || coordinates[0].length < 3) return [];
    const grades = pointGrades(coordinates);
    let dist = 0;
    return coordinates.map((c, i) => {
      if (i > 0) dist += haversineM(coordinates[i - 1], c);
      return { km: +(dist / 1000).toFixed(2), ele: Math.round(c[2]), grade: Math.round(grades[i] * 10) / 10 };
    });
  }, [coordinates]);

  if (data.length === 0) {
    return <p className="muted small">Brak danych o wysokości dla tej trasy.</p>;
  }

  return (
    <ResponsiveContainer width="100%" height={140}>
      <AreaChart
        data={data}
        margin={{ top: 5, right: 10, left: -20, bottom: 0 }}
        onMouseMove={(state: { activeTooltipIndex?: number }) => {
          const i = state?.activeTooltipIndex;
          if (onHover && i != null && coordinates[i]) onHover(coordinates[i]);
        }}
        onMouseLeave={() => onHover?.(null)}
      >
        <defs>
          <linearGradient id="ele" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0%" stopColor="#e8590c" stopOpacity={0.6} />
            <stop offset="100%" stopColor="#e8590c" stopOpacity={0.05} />
          </linearGradient>
        </defs>
        <XAxis dataKey="km" tick={{ fontSize: 11 }} unit=" km" />
        <YAxis tick={{ fontSize: 11 }} unit=" m" width={50} />
        <Tooltip content={<CustomTooltip />} />
        <Area type="monotone" dataKey="ele" stroke="#e8590c" fill="url(#ele)" strokeWidth={2} />
      </AreaChart>
    </ResponsiveContainer>
  );
}
