import type { WorkoutStep } from "@/features/planning"
import { COGGAN_ZONES } from "@/lib/power-zones"

/** Color de la zona de Coggan que contiene esa intensidad (los mismos colores que el dashboard). */
const zoneColor = (pct: number) => `var(--zone-${[...COGGAN_ZONES].reverse().find((z) => pct >= z.minPct)?.id ?? 1})`
export const fmtMin = (s: number) => (s >= 3600 ? `${Math.floor(s / 3600)} h ${String(Math.round((s % 3600) / 60)).padStart(2, "0")} min` : `${Math.round(s / 60)} min`)
const watts = (pct: number, ftp?: number | null) => (ftp ? Math.round((pct / 100) * ftp) : null)

/** Perfil de la sesión: ancho = duración, altura = intensidad (% FTP), color = zona. */
export function StepsProfile({ steps }: { steps: WorkoutStep[] }) {
  const total = steps.reduce((a, s) => a + s.durationSeconds, 0)
  if (total === 0) return null
  return (
    <div className="flex h-14 items-end gap-px" role="img" aria-label={`Perfil de la sesión: ${steps.map((s) => `${s.label} ${fmtMin(s.durationSeconds)} al ${s.pctFtpLow}-${s.pctFtpHigh}% del FTP`).join("; ")}`}>
      {steps.map((s, i) => {
        const mid = (s.pctFtpLow + s.pctFtpHigh) / 2
        return <div key={i} title={`${s.label} · ${fmtMin(s.durationSeconds)} · ${s.pctFtpLow}–${s.pctFtpHigh}% FTP`}
          style={{ width: `${(s.durationSeconds / total) * 100}%`, height: `${Math.min(100, (mid / 125) * 100)}%`, background: zoneColor(mid) }} className="min-w-px rounded-t-sm" />
      })}
    </div>
  )
}

export function StepsList({ steps, ftp }: { steps: WorkoutStep[]; ftp?: number | null }) {
  return (
    <table className="w-full text-xs tabular-nums">
      <thead className="text-left text-muted-foreground"><tr><th className="py-1 font-medium">Paso</th><th className="font-medium">Duración</th><th className="font-medium">% FTP</th>{ftp ? <th className="font-medium">Vatios</th> : null}</tr></thead>
      <tbody>
        {steps.map((s, i) => (
          <tr key={i} className="border-t">
            <td className="py-1">{s.label}</td><td>{fmtMin(s.durationSeconds)}</td><td>{s.pctFtpLow}–{s.pctFtpHigh}</td>
            {ftp ? <td>{watts(s.pctFtpLow, ftp)}–{watts(s.pctFtpHigh, ftp)} W</td> : null}
          </tr>
        ))}
      </tbody>
    </table>
  )
}
