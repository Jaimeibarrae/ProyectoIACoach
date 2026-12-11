import { useState } from "react"
import { Link } from "react-router-dom"
import { CircleAlert, ShieldCheck, TriangleAlert } from "lucide-react"
import { CartesianGrid, Line, LineChart, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Skeleton } from "@/components/ui/skeleton"
import { useAthlete } from "@/features/athlete"
import { useLoad } from "@/features/analysis"
import { useAdapt, useAssessment, useEntries, useSaveEntry, type ReadinessLevel, type WellnessEntry } from "@/features/recovery"
import { addDays, fmtDate, todayISO } from "@/lib/time"
import { ApiError } from "@/lib/api"
import { cn } from "@/lib/utils"

const LEVEL: Record<ReadinessLevel, { label: string; cls: string }> = {
  Unknown: { label: "Sin datos suficientes", cls: "bg-muted text-muted-foreground" },
  Green: { label: "Sin señales de fatiga", cls: "bg-emerald-500/20 text-emerald-300" },
  Amber: { label: "Atención", cls: "bg-amber-500/20 text-amber-300" },
  Red: { label: "Fatiga acumulada", cls: "bg-destructive/25 text-red-300" },
}
const tooltipStyle = { background: "var(--popover)", border: "1px solid var(--border)", borderRadius: 8, fontSize: 12 }
const sd = (iso: string) => fmtDate(iso)

function Score({ label, hint, value, onChange }: { label: string; hint: string; value: number | null; onChange: (v: number | null) => void }) {
  return (
    <fieldset>
      <legend className="mb-1 text-sm font-medium">{label} <span className="text-xs font-normal text-muted-foreground">({hint})</span></legend>
      <div className="flex gap-1" role="radiogroup" aria-label={label}>
        {[1, 2, 3, 4, 5].map((n) => (
          <Button key={n} type="button" size="sm" variant={value === n ? "default" : "outline"} className="w-9" role="radio" aria-checked={value === n} onClick={() => onChange(value === n ? null : n)}>{n}</Button>
        ))}
      </div>
    </fieldset>
  )
}

function EntryForm({ date, initial, onDate }: { date: string; initial: WellnessEntry | undefined; onDate: (d: string) => void }) {
  const save = useSaveEntry()
  const [f, setF] = useState({
    sleepHours: initial?.sleepHours ?? null as number | null, sleepQuality: initial?.sleepQuality ?? null as number | null, fatigue: initial?.fatigue ?? null as number | null,
    stress: initial?.stress ?? null as number | null, soreness: initial?.soreness ?? null as number | null, restingHr: initial?.restingHr ?? null as number | null, notes: initial?.notes ?? "",
  })
  const err = save.error instanceof ApiError ? save.error : null
  const num = (v: string) => (v === "" ? null : Number(v))
  return (
    <form className="grid gap-4 sm:grid-cols-2" onSubmit={(e) => { e.preventDefault(); save.mutate({ date, ...f, notes: f.notes.trim() || null }) }}>
      <label className="flex flex-col gap-1.5 text-sm font-medium">Fecha<Input type="date" max={todayISO()} value={date} onChange={(e) => onDate(e.target.value)} /></label>
      <label className="flex flex-col gap-1.5 text-sm font-medium">Horas de sueño
        <Input type="number" step="0.25" min={0} max={16} value={f.sleepHours ?? ""} onChange={(e) => setF({ ...f, sleepHours: num(e.target.value) })} />{err?.fields?.sleepHours && <span className="text-xs font-normal text-destructive">{err.fields.sleepHours[0]}</span>}</label>
      <Score label="Calidad del sueño" hint="1 mala · 5 buena" value={f.sleepQuality} onChange={(v) => setF({ ...f, sleepQuality: v })} />
      <Score label="Fatiga" hint="1 baja · 5 alta" value={f.fatigue} onChange={(v) => setF({ ...f, fatigue: v })} />
      <Score label="Estrés" hint="1 bajo · 5 alto" value={f.stress} onChange={(v) => setF({ ...f, stress: v })} />
      <Score label="Agujetas / molestias" hint="1 ninguna · 5 muchas" value={f.soreness} onChange={(v) => setF({ ...f, soreness: v })} />
      <label className="flex flex-col gap-1.5 text-sm font-medium">FC en reposo (lpm)
        <Input type="number" min={25} max={130} value={f.restingHr ?? ""} onChange={(e) => setF({ ...f, restingHr: num(e.target.value) })} />{err?.fields?.restingHr && <span className="text-xs font-normal text-destructive">{err.fields.restingHr[0]}</span>}</label>
      <label className="flex flex-col gap-1.5 text-sm font-medium">Notas<Input maxLength={500} value={f.notes} onChange={(e) => setF({ ...f, notes: e.target.value })} /></label>
      <div className="flex items-center gap-3 sm:col-span-2">
        <Button type="submit" disabled={save.isPending}>{save.isPending ? "Guardando…" : "Guardar el día"}</Button>
        {save.isSuccess && <span className="text-sm text-muted-foreground">Guardado.</span>}
        {err && !err.fields && <span className="text-sm text-destructive">{err.message}</span>}
      </div>
    </form>
  )
}

export default function RecoveryPage() {
  const { data: athlete } = useAthlete()
  const today = todayISO()
  const [date, setDate] = useState(today)
  const from = addDays(today, -29)
  const { data: entries } = useEntries(from, today)
  const { data: a, isPending, isError, error } = useAssessment()
  const { data: load } = useLoad(30)
  const adapt = useAdapt()
  const current = entries?.find((e) => e.date === date)
  const chart = (entries ?? []).map((e) => ({ date: e.date, fatigue: e.fatigue, stress: e.stress, soreness: e.soreness }))

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-6">
      <Card>
        <CardHeader><CardTitle>Valoración actual</CardTitle><CardDescription>Combina tu carga calculada con cómo te sientes. Son reglas simples y transparentes, no un diagnóstico.</CardDescription></CardHeader>
        <CardContent className="flex flex-col gap-4">
          {isPending && <Skeleton className="h-20 w-full" />}
          {isError && <Alert variant="destructive"><CircleAlert /><AlertTitle>No se pudo valorar</AlertTitle><AlertDescription>{(error as Error).message}</AlertDescription></Alert>}
          {a && (
            <>
              <div className="flex items-center gap-2"><Badge className={cn("border-0 text-sm", LEVEL[a.level].cls)}>{a.level === "Green" ? <ShieldCheck /> : a.level === "Unknown" ? null : <TriangleAlert />}{LEVEL[a.level].label}</Badge></div>
              {a.flags.length > 0 && <ul className="list-disc pl-5 text-sm">{a.flags.map((f) => <li key={f}>{f}</li>)}</ul>}
              <p className="text-sm">{a.suggestion}</p>
              {(a.level === "Amber" || a.level === "Red") && (
                <div className="flex flex-wrap items-center gap-3">
                  <Button variant="outline" size="sm" disabled={adapt.isPending} onClick={() => adapt.mutate()}>Adaptar mi próxima sesión</Button>
                  {adapt.data && <span className="text-sm text-muted-foreground">{adapt.data.message} {adapt.data.changed && <Link className="underline" to="/calendario">Ver calendario</Link>}</span>}
                  {adapt.error && <span className="text-sm text-destructive">{(adapt.error as Error).message}</span>}
                </div>
              )}
              <p className="text-xs text-muted-foreground">{a.disclaimer}</p>
            </>
          )}
        </CardContent>
      </Card>

      <Card>
        <CardHeader><CardTitle>¿Cómo te sientes?</CardTitle><CardDescription>Un registro por día (guardar de nuevo sobrescribe ese día). Rellena solo lo que quieras.</CardDescription></CardHeader>
        <CardContent>{athlete === null && <p className="text-sm text-muted-foreground">Crea tu perfil para registrar tu bienestar.</p>}{athlete ? <EntryForm key={`${date}-${current?.sleepHours}-${current?.fatigue}-${current?.notes}`} date={date} initial={current} onDate={setDate} /> : null}</CardContent>
      </Card>

      <div className="grid gap-6 md:grid-cols-2">
        <Card>
          <CardHeader><CardTitle>Balance de carga (TSB)</CardTitle><CardDescription>Últimos 30 días. Por debajo de −30 suele indicar fatiga alta.</CardDescription></CardHeader>
          <CardContent>
            {!load ? <Skeleton className="h-48 w-full" /> : load.hasData ? (
              <div className="h-48" role="img" aria-label="Gráfica del balance de carga TSB en los últimos 30 días"><ResponsiveContainer><LineChart data={load.series} margin={{ top: 4, right: 8, left: 0, bottom: 0 }}>
                <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" vertical={false} /><XAxis dataKey="date" tickFormatter={sd} tick={{ fontSize: 11 }} minTickGap={30} /><YAxis width={36} tick={{ fontSize: 11 }} />
                <ReferenceLine y={-30} stroke="var(--destructive)" strokeDasharray="4 4" /><Tooltip labelFormatter={(v) => sd(String(v))} formatter={(v) => [v, "TSB"]} contentStyle={tooltipStyle} />
                <Line dataKey="tsb" stroke="var(--chart-2)" strokeWidth={2} dot={false} isAnimationActive={false} /></LineChart></ResponsiveContainer></div>
            ) : <p className="py-8 text-center text-sm text-muted-foreground">Necesitas actividades con potencia y un FTP registrado.</p>}
          </CardContent>
        </Card>
        <Card>
          <CardHeader><CardTitle>Cómo te has sentido</CardTitle><CardDescription>Fatiga, estrés y agujetas (1–5).</CardDescription></CardHeader>
          <CardContent>
            {!entries ? <Skeleton className="h-48 w-full" /> : chart.length > 0 ? (
              <div className="h-48" role="img" aria-label="Gráfica de fatiga, estrés y agujetas en los últimos 30 días"><ResponsiveContainer><LineChart data={chart} margin={{ top: 4, right: 8, left: 0, bottom: 0 }}>
                <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" vertical={false} /><XAxis dataKey="date" tickFormatter={sd} tick={{ fontSize: 11 }} minTickGap={30} /><YAxis width={24} domain={[1, 5]} ticks={[1, 2, 3, 4, 5]} tick={{ fontSize: 11 }} />
                <Tooltip labelFormatter={(v) => sd(String(v))} contentStyle={tooltipStyle} />
                <Line dataKey="fatigue" name="Fatiga" stroke="var(--chart-1)" strokeWidth={2} connectNulls isAnimationActive={false} />
                <Line dataKey="stress" name="Estrés" stroke="var(--chart-3)" strokeWidth={2} connectNulls isAnimationActive={false} />
                <Line dataKey="soreness" name="Agujetas" stroke="var(--chart-2)" strokeWidth={2} connectNulls isAnimationActive={false} /></LineChart></ResponsiveContainer></div>
            ) : <p className="py-8 text-center text-sm text-muted-foreground">Aún no hay registros.</p>}
            <div className="mt-2 flex gap-4 text-xs text-muted-foreground"><span style={{ color: "var(--chart-1)" }}>● Fatiga</span><span style={{ color: "var(--chart-3)" }}>● Estrés</span><span style={{ color: "var(--chart-2)" }}>● Agujetas</span></div>
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
