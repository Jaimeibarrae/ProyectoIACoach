/** Zonas de potencia de Coggan (7 zonas) como % del FTP. Cálculo determinista, sin IA. */
export interface PowerZone { id: number; name: string; minPct: number; maxPct: number | null }

export const COGGAN_ZONES: PowerZone[] = [
  { id: 1, name: "Recuperación activa", minPct: 0, maxPct: 55 },
  { id: 2, name: "Resistencia", minPct: 56, maxPct: 75 },
  { id: 3, name: "Tempo", minPct: 76, maxPct: 90 },
  { id: 4, name: "Umbral", minPct: 91, maxPct: 105 },
  { id: 5, name: "VO2max", minPct: 106, maxPct: 120 },
  { id: 6, name: "Capacidad anaeróbica", minPct: 121, maxPct: 150 },
  { id: 7, name: "Neuromuscular", minPct: 151, maxPct: null },
]

export function zoneWatts(z: PowerZone, ftp: number): { min: number; max: number | null } {
  return { min: Math.round((ftp * z.minPct) / 100), max: z.maxPct === null ? null : Math.round((ftp * z.maxPct) / 100) }
}
