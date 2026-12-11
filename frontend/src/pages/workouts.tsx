import { useState } from "react"
import { Link } from "react-router-dom"
import { CalendarPlus, CircleAlert } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { StepsList, StepsProfile, fmtMin } from "@/components/planning/steps"
import { TYPE_LABEL, useAddWorkout, usePreview, useTemplates, type WorkoutType } from "@/features/planning"
import { useAthlete } from "@/features/athlete"
import { todayISO } from "@/lib/time"
import { ApiError } from "@/lib/api"

const TYPES = (Object.keys(TYPE_LABEL) as WorkoutType[]).filter((t) => t !== "Rest")
const selectCls = "h-9 w-full rounded-md border bg-transparent px-3 text-sm shadow-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50"

export default function WorkoutsPage() {
  const { data: templates } = useTemplates()
  const { data: athlete } = useAthlete()
  const ftp = athlete?.currentMetrics.find((m) => m.type === "FtpWatts")?.value ?? null
  const [type, setType] = useState<WorkoutType>("SweetSpot")
  const [minutes, setMinutes] = useState(75)
  const [date, setDate] = useState(todayISO())
  const [name, setName] = useState("")
  const valid = minutes >= 20 && minutes <= 480
  const { data: preview, isError } = usePreview(type, valid ? minutes : 60)
  const add = useAddWorkout()
  const err = add.error instanceof ApiError ? add.error : null

  return (
    <div className="mx-auto flex w-full max-w-5xl flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>Constructor de sesiones</CardTitle>
          <CardDescription>Elige tipo y duración: el sistema calcula los pasos como % de tu FTP{ftp ? ` (FTP actual ${ftp} W)` : ". Registra tu FTP en Perfil para ver los vatios"}. El TSS es una estimación.</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <div className="grid gap-3 sm:grid-cols-4">
            <label className="flex flex-col gap-1.5 text-sm font-medium">Tipo
              <select className={selectCls} value={type} onChange={(e) => setType(e.target.value as WorkoutType)}>{TYPES.map((t) => <option key={t} value={t}>{TYPE_LABEL[t]}</option>)}</select></label>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Duración (min)
              <Input type="number" min={20} max={480} value={minutes} onChange={(e) => setMinutes(Number(e.target.value))} aria-invalid={!valid} />
              {!valid && <span className="text-xs font-normal text-destructive">Entre 20 y 480.</span>}</label>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Fecha<Input type="date" value={date} onChange={(e) => setDate(e.target.value)} /></label>
            <label className="flex flex-col gap-1.5 text-sm font-medium">Nombre (opcional)<Input maxLength={120} value={name} placeholder={TYPE_LABEL[type]} onChange={(e) => setName(e.target.value)} /></label>
          </div>
          {isError && <Alert variant="destructive"><CircleAlert /><AlertTitle>No se pudo generar la vista previa</AlertTitle><AlertDescription>Comprueba que el backend está en marcha.</AlertDescription></Alert>}
          {preview && valid && (
            <div className="flex flex-col gap-3 rounded-lg border p-3">
              <StepsProfile steps={preview.steps} />
              <div className="text-sm text-muted-foreground tabular-nums">Total {fmtMin(preview.durationSeconds)} · TSS estimado ~{preview.estimatedTss}</div>
              <StepsList steps={preview.steps} ftp={ftp} />
            </div>
          )}
          <div className="flex flex-wrap items-center gap-3">
            <Button disabled={!valid || !athlete || add.isPending} onClick={() => add.mutate({ date, type, name: name.trim() || TYPE_LABEL[type], durationMinutes: minutes })}><CalendarPlus /> Programar en el calendario</Button>
            {add.isSuccess && <span className="text-sm text-muted-foreground">Programada. <Link className="underline" to="/calendario">Ver calendario</Link></span>}
            {athlete === null && <span className="text-sm text-muted-foreground">Crea tu perfil primero.</span>}
            {err && <span className="text-sm text-destructive">{err.fields ? Object.values(err.fields).flat().join(" ") : err.message}</span>}
          </div>
        </CardContent>
      </Card>

      <Card>
        <CardHeader><CardTitle>Plantillas</CardTitle><CardDescription>Punto de partida habitual. Pulsa "Usar" para cargarla en el constructor.</CardDescription></CardHeader>
        <CardContent className="grid gap-3 sm:grid-cols-2">
          {templates?.map((t) => (
            <div key={t.id} className="flex flex-col gap-2 rounded-lg border p-3">
              <div className="flex items-baseline justify-between gap-2"><span className="font-medium">{t.name}</span><span className="text-xs text-muted-foreground">{TYPE_LABEL[t.type]} · {t.defaultMinutes} min</span></div>
              <p className="text-sm text-muted-foreground">{t.description}</p>
              <Button variant="outline" size="sm" className="self-start" onClick={() => { setType(t.type); setMinutes(t.defaultMinutes); setName(t.name); window.scrollTo({ top: 0, behavior: "smooth" }) }}>Usar</Button>
            </div>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}
