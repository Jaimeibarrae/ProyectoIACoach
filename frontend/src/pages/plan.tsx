import { useState } from "react"
import { Link } from "react-router-dom"
import { CircleAlert, Trash2 } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { useAthlete } from "@/features/athlete"
import { useCreatePlan, useDeletePlan, usePlans, type PlanGoal, type Weekday } from "@/features/planning"
import { addDays, fmtDate, mondayOf, todayISO } from "@/lib/time"
import { ApiError } from "@/lib/api"

const GOALS: Record<PlanGoal, { label: string; help: string }> = {
  Base: { label: "Base aeróbica", help: "Mucho volumen suave y algo de tempo/sweet spot." },
  Ftp: { label: "Subir el FTP", help: "Alterna sweet spot y umbral semana a semana." },
  Event: { label: "Preparar un evento", help: "Progresa a umbral y VO2max y baja la carga la última semana." },
}
const DAYS: { key: Weekday; label: string }[] = [
  { key: "Monday", label: "Lun" }, { key: "Tuesday", label: "Mar" }, { key: "Wednesday", label: "Mié" }, { key: "Thursday", label: "Jue" },
  { key: "Friday", label: "Vie" }, { key: "Saturday", label: "Sáb" }, { key: "Sunday", label: "Dom" },
]
const selectCls = "h-9 w-full rounded-md border bg-transparent px-3 text-sm shadow-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50"

export default function PlanPage() {
  const { data: athlete } = useAthlete()
  const { data: plans } = usePlans()
  const create = useCreatePlan(); const del = useDeletePlan()
  const [f, setF] = useState({ name: "", goal: "Base" as PlanGoal, startDate: addDays(mondayOf(todayISO()), 7), weeks: 8, hoursPerWeek: 6, eventDate: "" })
  const [days, setDays] = useState<Weekday[]>(["Tuesday", "Thursday", "Saturday", "Sunday"])
  const err = create.error instanceof ApiError ? create.error : null
  const fe = (k: string) => err?.fields?.[k]?.[0]
  const toggle = (d: Weekday) => setDays((x) => (x.includes(d) ? x.filter((y) => y !== d) : [...x, d]))

  return (
    <div className="mx-auto flex w-full max-w-4xl flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>Nuevo plan de entrenamiento</CardTitle>
          <CardDescription>Se genera con reglas fijas (bloques de 3 semanas de carga + 1 de descarga), no con IA, y se vuelca en tu calendario. Podrás editar o eliminar cada sesión.</CardDescription>
        </CardHeader>
        <CardContent>
          <form className="grid gap-4 sm:grid-cols-2" onSubmit={(e) => { e.preventDefault(); create.mutate({ ...f, name: f.name.trim(), days, eventDate: f.goal === "Event" ? f.eventDate || null : null }) }}>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Nombre
              <Input required maxLength={120} value={f.name} placeholder="Plan de primavera" onChange={(e) => setF({ ...f, name: e.target.value })} />
              {fe("name") && <span className="text-xs font-normal text-destructive">{fe("name")}</span>}</label>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Objetivo
              <select className={selectCls} value={f.goal} onChange={(e) => setF({ ...f, goal: e.target.value as PlanGoal })}>{Object.entries(GOALS).map(([k, v]) => <option key={k} value={k}>{v.label}</option>)}</select>
              <span className="text-xs font-normal text-muted-foreground">{GOALS[f.goal].help}</span></label>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Inicio<Input type="date" value={f.startDate} onChange={(e) => setF({ ...f, startDate: e.target.value })} /></label>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Semanas (4–16)
              <Input type="number" min={4} max={16} value={f.weeks} onChange={(e) => setF({ ...f, weeks: Number(e.target.value) })} />{fe("weeks") && <span className="text-xs font-normal text-destructive">{fe("weeks")}</span>}</label>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Horas por semana
              <Input type="number" min={2} max={25} step={0.5} value={f.hoursPerWeek} onChange={(e) => setF({ ...f, hoursPerWeek: Number(e.target.value) })} />{fe("hoursPerWeek") && <span className="text-xs font-normal text-destructive">{fe("hoursPerWeek")}</span>}</label>
            {f.goal === "Event" && (
              <label className="flex flex-col gap-1.5 text-sm font-medium">Fecha del evento
                <Input type="date" required value={f.eventDate} onChange={(e) => setF({ ...f, eventDate: e.target.value })} />{fe("eventDate") && <span className="text-xs font-normal text-destructive">{fe("eventDate")}</span>}</label>
            )}
            <fieldset className="sm:col-span-2"><legend className="mb-1.5 text-sm font-medium">Días disponibles</legend>
              <div className="flex flex-wrap gap-2">{DAYS.map((d) => (
                <Button key={d.key} type="button" size="sm" variant={days.includes(d.key) ? "default" : "outline"} aria-pressed={days.includes(d.key)} onClick={() => toggle(d.key)}>{d.label}</Button>))}</div>
              {fe("days") && <span className="text-xs text-destructive">{fe("days")}</span>}</fieldset>
            <div className="flex flex-wrap items-center gap-3 sm:col-span-2">
              <Button type="submit" disabled={!athlete || create.isPending}>{create.isPending ? "Generando…" : "Generar plan"}</Button>
              {athlete === null && <span className="text-sm text-muted-foreground">Crea tu perfil primero.</span>}
              {create.isSuccess && <span className="text-sm text-muted-foreground">Plan creado con {create.data.workouts} sesiones. <Link className="underline" to="/calendario">Ver calendario</Link></span>}
              {err && !err.fields && <span className="text-sm text-destructive">{err.message}</span>}
            </div>
          </form>
        </CardContent>
      </Card>

      <Card>
        <CardHeader><CardTitle>Planes creados</CardTitle></CardHeader>
        <CardContent>
          {plans && plans.length === 0 && <p className="text-sm text-muted-foreground">Todavía no has creado ningún plan.</p>}
          {!plans && <Alert><CircleAlert /><AlertTitle>Cargando planes…</AlertTitle><AlertDescription>Si no aparecen, comprueba que el backend está en marcha.</AlertDescription></Alert>}
          <ul className="flex flex-col">
            {plans?.map((p) => (
              <li key={p.id} className="flex flex-wrap items-center gap-3 border-b py-3 last:border-0">
                <div className="flex min-w-0 flex-1 flex-col"><span className="font-medium">{p.name} <Badge variant="outline">{GOALS[p.goal].label}</Badge></span>
                  <span className="text-xs text-muted-foreground">{fmtDate(p.startDate, { day: "numeric", month: "short", year: "numeric" })} · {p.weeks} semanas · {p.hoursPerWeek} h/sem · {p.workouts} sesiones{p.eventDate ? ` · evento ${fmtDate(p.eventDate)}` : ""}</span></div>
                <Button variant="ghost" size="icon" aria-label={`Eliminar ${p.name}`} disabled={del.isPending} onClick={() => { if (confirm(`¿Eliminar el plan "${p.name}" y sus ${p.workouts} sesiones?`)) del.mutate(p.id) }}><Trash2 className="size-4" /></Button>
              </li>
            ))}
          </ul>
        </CardContent>
      </Card>
    </div>
  )
}
