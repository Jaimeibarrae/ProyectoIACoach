import { useMemo, useState } from "react"
import { Link } from "react-router-dom"
import { ChevronLeft, ChevronRight, CircleAlert, Plus, Trash2 } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { StepsList, StepsProfile, fmtMin } from "@/components/planning/steps"
import { STATUS_LABEL, TYPE_LABEL, useAddWorkout, useDeleteWorkout, useTemplates, useUpdateWorkout, useWorkouts, type Workout } from "@/features/planning"
import { useActivities } from "@/features/activities"
import { useAthlete } from "@/features/athlete"
import { addDays, fmtDate, localISO, mondayOf, todayISO } from "@/lib/time"
import { ApiError } from "@/lib/api"
import { cn } from "@/lib/utils"

const cap = (s: string) => s.charAt(0).toUpperCase() + s.slice(1)
const DOW = ["L", "M", "X", "J", "V", "S", "D"]
const chip: Record<Workout["status"], string> = {
  planned: "bg-primary/15 text-foreground", done: "bg-emerald-500/20 text-emerald-300", missed: "bg-destructive/20 text-red-300",
  skipped: "bg-muted text-muted-foreground line-through", rest: "bg-muted text-muted-foreground",
}
const selectCls = "h-9 w-full rounded-md border bg-transparent px-3 text-sm shadow-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50"

function AddForm({ date }: { date: string }) {
  const { data: templates } = useTemplates()
  const add = useAddWorkout()
  const [tpl, setTpl] = useState("endurance")
  const [minutes, setMinutes] = useState<number | "">("")
  const t = templates?.find((x) => x.id === tpl)
  const err = add.error instanceof ApiError ? add.error : null
  return (
    <form className="grid gap-2 rounded-lg border p-3 sm:grid-cols-[1fr_8rem_auto]" onSubmit={(e) => { e.preventDefault(); add.mutate({ date, templateId: tpl, durationMinutes: minutes === "" ? undefined : minutes }) }}>
      <select className={selectCls} value={tpl} onChange={(e) => setTpl(e.target.value)} aria-label="Plantilla">{templates?.map((x) => <option key={x.id} value={x.id}>{x.name}</option>)}</select>
      <Input type="number" min={20} max={480} placeholder={`${t?.defaultMinutes ?? 60} min`} value={minutes} onChange={(e) => setMinutes(e.target.value ? Number(e.target.value) : "")} aria-label="Duración en minutos" />
      <Button type="submit" size="sm" disabled={add.isPending}><Plus /> Añadir</Button>
      {err && <span className="text-xs text-destructive sm:col-span-3">{err.fields ? Object.values(err.fields).flat().join(" ") : err.message}</span>}
    </form>
  )
}

function WorkoutRow({ w, ftp }: { w: Workout; ftp: number | null }) {
  const upd = useUpdateWorkout(); const del = useDeleteWorkout()
  const [open, setOpen] = useState(false)
  return (
    <li className="rounded-lg border p-3">
      <div className="flex flex-wrap items-center gap-2">
        <span className="font-medium">{w.name}</span>
        <Badge variant="outline">{TYPE_LABEL[w.type]}</Badge>
        <Badge className={cn("border-0", chip[w.status])}>{STATUS_LABEL[w.status]}</Badge>
        <span className="ml-auto text-xs text-muted-foreground tabular-nums">{fmtMin(w.durationSeconds)} · TSS ~{w.estimatedTss}</span>
      </div>
      {w.steps.length > 0 && <div className="mt-2"><StepsProfile steps={w.steps} /></div>}
      {w.description && <p className="mt-2 text-xs text-muted-foreground">{w.description}</p>}
      <div className="mt-2 flex flex-wrap gap-2">
        {w.steps.length > 0 && <Button variant="ghost" size="sm" onClick={() => setOpen((o) => !o)}>{open ? "Ocultar pasos" : "Ver pasos"}</Button>}
        {w.status !== "done" && w.type !== "Rest" && (
          <Button variant="ghost" size="sm" disabled={upd.isPending} onClick={() => upd.mutate({ id: w.id, date: w.date, skipped: !w.skipped })}>{w.skipped ? "Reactivar" : "Omitir"}</Button>
        )}
        <Button variant="ghost" size="sm" disabled={del.isPending} aria-label={`Eliminar ${w.name}`} onClick={() => { if (confirm(`¿Eliminar "${w.name}"?`)) del.mutate(w.id) }}><Trash2 /></Button>
      </div>
      {open && <div className="mt-2"><StepsList steps={w.steps} ftp={ftp} /></div>}
    </li>
  )
}

export default function CalendarPage() {
  const [month, setMonth] = useState(() => todayISO().slice(0, 8) + "01")
  const [selected, setSelected] = useState(todayISO())
  const gridStart = mondayOf(month)
  const gridEnd = addDays(gridStart, 41)
  const { data: workouts, isError, error } = useWorkouts(gridStart, gridEnd)
  const { data: acts } = useActivities()
  const { data: athlete } = useAthlete()
  const ftp = athlete?.currentMetrics.find((m) => m.type === "FtpWatts")?.value ?? null
  const today = todayISO()

  const days = useMemo(() => Array.from({ length: 42 }, (_, i) => addDays(gridStart, i)), [gridStart])
  const byDay = useMemo(() => { const m = new Map<string, Workout[]>(); for (const w of workouts ?? []) m.set(w.date, [...(m.get(w.date) ?? []), w]); return m }, [workouts])
  const actsByDay = useMemo(() => { const m = new Map<string, { id: string; name: string; durationSeconds: number }[]>(); for (const a of acts?.items ?? []) { const d = localISO(new Date(a.startTimeUtc)); m.set(d, [...(m.get(d) ?? []), a]) } return m }, [acts])

  const shift = (n: number) => { const d = new Date(month + "T00:00:00"); d.setMonth(d.getMonth() + n); setMonth(localISO(d)) }
  const monthLabel = cap(new Date(month + "T00:00:00").toLocaleDateString("es", { month: "long", year: "numeric" }).replace(" de ", " "))
  const dayW = byDay.get(selected) ?? []; const dayA = actsByDay.get(selected) ?? []

  return (
    <div className="mx-auto flex w-full max-w-6xl flex-col gap-6">
      <Card>
        <CardHeader className="flex-row items-center justify-between gap-2">
          <div><CardTitle>{monthLabel}</CardTitle><CardDescription>Sesiones planificadas y actividades realizadas. Pulsa un día para ver el detalle o añadir una sesión.</CardDescription></div>
          <div className="flex gap-1">
            <Button variant="outline" size="icon" aria-label="Mes anterior" onClick={() => shift(-1)}><ChevronLeft /></Button>
            <Button variant="outline" size="sm" onClick={() => { setMonth(today.slice(0, 8) + "01"); setSelected(today) }}>Hoy</Button>
            <Button variant="outline" size="icon" aria-label="Mes siguiente" onClick={() => shift(1)}><ChevronRight /></Button>
          </div>
        </CardHeader>
        <CardContent>
          {isError && <Alert variant="destructive" className="mb-3"><CircleAlert /><AlertTitle>No se pudo cargar el calendario</AlertTitle><AlertDescription>{(error as Error).message}</AlertDescription></Alert>}
          <div className="grid grid-cols-7 gap-px overflow-hidden rounded-lg border bg-border text-xs">
            {DOW.map((d) => <div key={d} className="bg-card px-2 py-1.5 text-center font-medium text-muted-foreground">{d}</div>)}
            {days.map((d) => {
              const ws = byDay.get(d) ?? []; const as = actsByDay.get(d) ?? []
              return (
                <button key={d} type="button" onClick={() => setSelected(d)} aria-label={`${fmtDate(d, { day: "numeric", month: "long" })}: ${ws.length} sesiones, ${as.length} actividades`} aria-pressed={selected === d}
                  className={cn("flex min-h-20 flex-col items-stretch gap-1 bg-card p-1.5 text-left outline-none hover:bg-accent focus-visible:ring-2 focus-visible:ring-ring", d.slice(0, 7) !== month.slice(0, 7) && "opacity-45", selected === d && "bg-accent")}>
                  <span className={cn("self-start rounded-full px-1.5 tabular-nums", d === today && "bg-primary text-primary-foreground")}>{Number(d.slice(8))}</span>
                  {ws.slice(0, 2).map((w) => <span key={w.id} className={cn("truncate rounded px-1", chip[w.status])}>{w.name.replace(/^S\d+ · /, "")}</span>)}
                  {ws.length > 2 && <span className="text-muted-foreground">+{ws.length - 2}</span>}
                  {as.length > 0 && <span className="truncate rounded border border-emerald-500/40 px-1 text-emerald-300">● {as.length} act.</span>}
                </button>
              )
            })}
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader><CardTitle>{cap(fmtDate(selected, { weekday: "long", day: "numeric", month: "long" }))}</CardTitle></CardHeader>
        <CardContent className="flex flex-col gap-4">
          {dayW.length === 0 && dayA.length === 0 && <p className="text-sm text-muted-foreground">Nada planificado ni realizado este día.</p>}
          {dayW.length > 0 && <ul className="flex flex-col gap-3">{dayW.map((w) => <WorkoutRow key={w.id} w={w} ftp={ftp} />)}</ul>}
          {dayA.length > 0 && (
            <div><h3 className="mb-1 text-xs font-medium text-muted-foreground uppercase">Actividades</h3>
              <ul className="text-sm">{dayA.map((a) => <li key={a.id}><Link className="hover:underline" to={`/actividades/${a.id}`}>{a.name}</Link> <span className="text-xs text-muted-foreground">· {fmtMin(a.durationSeconds)}</span></li>)}</ul></div>
          )}
          {athlete && <AddForm date={selected} />}
          {athlete === null && <p className="text-sm text-muted-foreground">Crea tu perfil para planificar sesiones.</p>}
        </CardContent>
      </Card>
    </div>
  )
}
