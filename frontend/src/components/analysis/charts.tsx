import { Bar, CartesianGrid, ComposedChart, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis, ReferenceLine } from "recharts"
import type { CurvePoint, LoadPoint } from "@/features/analysis"

const tooltipStyle = { background: "var(--popover)", border: "1px solid var(--border)", borderRadius: 8, fontSize: 12 }
const shortDate = (iso: string) => new Date(iso + "T00:00:00").toLocaleDateString("es", { day: "numeric", month: "short" })
const dur = (s: number) => (s < 60 ? `${s} s` : s < 3600 ? `${s / 60} min` : `${s / 3600} h`)

/** CTL (forma) y ATL (fatiga) como líneas; TSS diario como barras suaves. TSB se muestra aparte en los KPIs. */
export function LoadChart({ data }: { data: LoadPoint[] }) {
  return (
    <div className="w-full">
     <div className="h-64 w-full" role="img" aria-label="Gráfica de CTL, ATL y TSS diario">
      <ResponsiveContainer>
        <ComposedChart data={data} margin={{ top: 4, right: 8, bottom: 0, left: 0 }}>
          <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" vertical={false} />
          <XAxis dataKey="date" tickFormatter={shortDate} tick={{ fontSize: 11 }} minTickGap={32} />
          <YAxis width={36} tick={{ fontSize: 11 }} />
          <Tooltip labelFormatter={(v) => shortDate(String(v))} contentStyle={tooltipStyle}
            formatter={(v, n) => [Number(v).toFixed(1), n === "tss" ? "TSS del día" : n === "ctl" ? "CTL · forma" : "ATL · fatiga"]} />
          <Bar dataKey="tss" fill="var(--muted-foreground)" fillOpacity={0.25} isAnimationActive={false} />
          <Line type="monotone" dataKey="ctl" stroke="var(--chart-2)" strokeWidth={2} dot={false} isAnimationActive={false} />
          <Line type="monotone" dataKey="atl" stroke="var(--chart-1)" strokeWidth={2} dot={false} isAnimationActive={false} />
        </ComposedChart>
      </ResponsiveContainer>
     </div>
      <div className="mt-2 flex gap-4 text-xs text-muted-foreground">
        <span><span className="mr-1 inline-block h-0.5 w-4 align-middle" style={{ background: "var(--chart-2)" }} />CTL</span>
        <span><span className="mr-1 inline-block h-0.5 w-4 align-middle" style={{ background: "var(--chart-1)" }} />ATL</span>
        <span><span className="mr-1 inline-block size-2 align-middle bg-muted-foreground/30" /> TSS diario</span>
      </div>
    </div>
  )
}

/** Curva de potencia: eje X logarítmico entre 5 s y 60 min. */
export function PowerCurveChart({ points, ftp }: { points: CurvePoint[]; ftp?: number | null }) {
  return (
    <div className="h-64 w-full" role="img" aria-label="Curva de potencia de 5 segundos a 60 minutos">
      <ResponsiveContainer>
        <LineChart data={points} margin={{ top: 4, right: 12, bottom: 0, left: 0 }}>
          <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" vertical={false} />
          <XAxis dataKey="seconds" type="number" scale="log" domain={[5, 3600]} ticks={[5, 30, 60, 300, 1200, 3600]} tickFormatter={dur} tick={{ fontSize: 11 }} />
          <YAxis width={56} tick={{ fontSize: 11 }} domain={[0, "auto"]} tickFormatter={(v) => `${v} W`} />
          {ftp ? <ReferenceLine y={ftp} stroke="var(--muted-foreground)" strokeDasharray="4 4" label={{ value: `FTP ${ftp} W`, fontSize: 11, fill: "var(--muted-foreground)", position: "insideBottomRight" }} /> : null}
          <Tooltip labelFormatter={(v) => dur(Number(v))} formatter={(v) => [`${v} W`, "Mejor esfuerzo"]} contentStyle={tooltipStyle} />
          <Line type="monotone" dataKey="watts" stroke="var(--chart-1)" strokeWidth={2} dot={{ r: 3 }} isAnimationActive={false} />
        </LineChart>
      </ResponsiveContainer>
    </div>
  )
}

export { dur as formatDuration }
