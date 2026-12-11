import { useState, type FormEvent, type ReactNode } from "react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Skeleton } from "@/components/ui/skeleton"
import { ApiError } from "@/lib/api"
import {
  useAddMetric, useAthlete, useMetricHistory, useSaveProfile,
  type Athlete, type MetricInput, type MetricMethod, type MetricType, type ProfileInput,
} from "@/features/athlete"

const METRICS: { type: MetricType; label: string; unit: string }[] = [
  { type: "FtpWatts", label: "FTP", unit: "W" },
  { type: "WeightKg", label: "Peso", unit: "kg" },
  { type: "MaxHeartRate", label: "FC máxima", unit: "lpm" },
  { type: "ThresholdHeartRate", label: "FC umbral", unit: "lpm" },
  { type: "MaxPowerWatts", label: "Potencia máx.", unit: "W" },
]
const METHODS: Record<MetricMethod, string> = {
  manual: "Manual", test20: "Test 20 min", ramp: "Test rampa", estimated: "Estimado", imported: "Importado",
}
const DISCIPLINES = { road: "Ruta", mtb: "MTB", gravel: "Gravel", track: "Pista", triathlon: "Triatlón" }
const LEVELS = { beginner: "Principiante", intermediate: "Intermedio", advanced: "Avanzado", elite: "Élite" }
const today = () => new Date().toISOString().slice(0, 10)
const selectCls = "h-9 w-full rounded-md border bg-transparent px-3 text-sm shadow-xs outline-none focus-visible:ring-[3px] focus-visible:ring-ring/50"

function Field({ label, error, children }: { label: string; error?: string; children: ReactNode }) {
  return (
    <label className="flex flex-col gap-1.5 text-sm font-medium">
      {label}
      {children}
      {error && <span className="text-xs font-normal text-destructive">{error}</span>}
    </label>
  )
}

function ProfileForm({ athlete }: { athlete: Athlete | null | undefined }) {
  const save = useSaveProfile()
  const [f, setF] = useState<ProfileInput>(() => athlete
    ? { name: athlete.name, birthDate: athlete.birthDate, heightCm: athlete.heightCm, sex: athlete.sex, discipline: athlete.discipline, experienceLevel: athlete.experienceLevel }
    : { name: "", birthDate: null, heightCm: null, sex: null, discipline: "road", experienceLevel: "intermediate" })

  const err = save.error instanceof ApiError ? save.error : null
  const onSubmit = (e: FormEvent) => { e.preventDefault(); save.mutate(f) }

  return (
    <Card>
      <CardHeader>
        <CardTitle className="flex items-center gap-2">
          Datos personales {athlete?.isDemo && <Badge variant="secondary">Perfil demo</Badge>}
        </CardTitle>
        <CardDescription>Datos estables. FTP, peso y frecuencias se registran abajo con su historial.</CardDescription>
      </CardHeader>
      <CardContent>
        <form onSubmit={onSubmit} className="grid gap-4 sm:grid-cols-2">
          <Field label="Nombre" error={err?.fields?.name?.[0]}>
            <Input required maxLength={120} value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
          </Field>
          <Field label="Fecha de nacimiento" error={err?.fields?.birthDate?.[0]}>
            <Input type="date" value={f.birthDate ?? ""} onChange={(e) => setF({ ...f, birthDate: e.target.value || null })} />
          </Field>
          <Field label="Altura (cm)" error={err?.fields?.heightCm?.[0]}>
            <Input type="number" min={100} max={230} value={f.heightCm ?? ""} onChange={(e) => setF({ ...f, heightCm: e.target.value ? Number(e.target.value) : null })} />
          </Field>
          <Field label="Sexo (opcional)">
            <Input maxLength={20} value={f.sex ?? ""} onChange={(e) => setF({ ...f, sex: e.target.value || null })} />
          </Field>
          <Field label="Disciplina">
            <select className={selectCls} value={f.discipline} onChange={(e) => setF({ ...f, discipline: e.target.value })}>
              {Object.entries(DISCIPLINES).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </Field>
          <Field label="Nivel de experiencia">
            <select className={selectCls} value={f.experienceLevel} onChange={(e) => setF({ ...f, experienceLevel: e.target.value })}>
              {Object.entries(LEVELS).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </Field>
          <div className="flex items-center gap-3 sm:col-span-2">
            <Button type="submit" disabled={save.isPending}>{save.isPending ? "Guardando…" : athlete ? "Guardar cambios" : "Crear perfil"}</Button>
            {save.isSuccess && <span className="text-sm text-muted-foreground">Guardado.</span>}
            {err && !err.fields && <span className="text-sm text-destructive">{err.message}</span>}
          </div>
        </form>
      </CardContent>
    </Card>
  )
}

function MetricRow({ type, label, unit }: { type: MetricType; label: string; unit: string }) {
  const { data: athlete } = useAthlete()
  const { data: history } = useMetricHistory(type)
  const add = useAddMetric()
  const current = athlete?.currentMetrics.find((m) => m.type === type)
  const [open, setOpen] = useState(false)
  const [m, setM] = useState<MetricInput>({ type, value: 0, effectiveDate: today(), method: "manual", isProvisional: false, notes: null })
  const err = add.error instanceof ApiError ? add.error : null

  const onSubmit = (e: FormEvent) => {
    e.preventDefault()
    add.mutate(m, { onSuccess: () => setOpen(false) })
  }

  return (
    <li className="flex flex-col gap-3 border-b py-4 last:border-0">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <div>
          <div className="text-sm text-muted-foreground">{label}</div>
          {current ? (
            <div className="flex items-baseline gap-2">
              <span className="text-2xl font-semibold tabular-nums">{current.value} <span className="text-sm font-normal text-muted-foreground">{unit}</span></span>
              <span className="text-xs text-muted-foreground">{current.effectiveDate} · {METHODS[current.method]}</span>
              {current.isProvisional && <Badge variant="outline">Provisional</Badge>}
            </div>
          ) : <div className="text-sm text-muted-foreground">Sin registrar</div>}
        </div>
        <Button variant="outline" size="sm" onClick={() => setOpen((o) => !o)} disabled={!athlete}>{open ? "Cancelar" : "Registrar valor"}</Button>
      </div>

      {open && (
        <form onSubmit={onSubmit} className="grid gap-3 rounded-lg border p-3 sm:grid-cols-4">
          <Field label={`Valor (${unit})`} error={err?.fields?.value?.[0]}>
            <Input required type="number" step="0.1" value={m.value || ""} onChange={(e) => setM({ ...m, value: Number(e.target.value) })} />
          </Field>
          <Field label="Fecha efectiva" error={err?.fields?.effectiveDate?.[0]}>
            <Input type="date" max={today()} value={m.effectiveDate} onChange={(e) => setM({ ...m, effectiveDate: e.target.value })} />
          </Field>
          <Field label="Método">
            <select className={selectCls} value={m.method} onChange={(e) => setM({ ...m, method: e.target.value as MetricMethod })}>
              {Object.entries(METHODS).map(([k, v]) => <option key={k} value={k}>{v}</option>)}
            </select>
          </Field>
          <label className="flex items-end gap-2 pb-2 text-sm">
            <input type="checkbox" checked={m.isProvisional} onChange={(e) => setM({ ...m, isProvisional: e.target.checked })} /> Provisional
          </label>
          <div className="flex items-center gap-3 sm:col-span-4">
            <Button type="submit" size="sm" disabled={add.isPending}>{add.isPending ? "Guardando…" : "Añadir al historial"}</Button>
            {err && !err.fields && <span className="text-sm text-destructive">{err.message}</span>}
          </div>
        </form>
      )}

      {history && history.length > 1 && (
        <details className="text-sm">
          <summary className="cursor-pointer text-muted-foreground">Historial ({history.length})</summary>
          <ul className="mt-2 flex flex-col gap-1 tabular-nums">
            {history.map((h) => (
              <li key={h.id} className="flex gap-3 text-muted-foreground">
                <span>{h.effectiveDate}</span><span className="text-foreground">{h.value} {unit}</span><span>{METHODS[h.method]}</span>
              </li>
            ))}
          </ul>
        </details>
      )}
    </li>
  )
}

export default function ProfilePage() {
  const { data: athlete, isPending, isError, error } = useAthlete()
  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      {isPending && <Skeleton className="h-64 w-full" />}
      {isError && (
        <Alert variant="destructive">
          <AlertTitle>No se pudo cargar el perfil</AlertTitle>
          <AlertDescription>{(error as Error).message}</AlertDescription>
        </Alert>
      )}
      {!isPending && !isError && (
        <>
          {athlete === null && (
            <Alert><AlertTitle>Aún no hay perfil</AlertTitle><AlertDescription>Crea tu perfil para poder registrar FTP, peso y frecuencias cardíacas.</AlertDescription></Alert>
          )}
          <ProfileForm key={athlete?.id ?? "new"} athlete={athlete} />
          <Card>
            <CardHeader>
              <CardTitle>Métricas</CardTitle>
              <CardDescription>Cada valor se añade con fecha y método; los anteriores nunca se sobrescriben.</CardDescription>
            </CardHeader>
            <CardContent><ul>{METRICS.map((x) => <MetricRow key={x.type} {...x} />)}</ul></CardContent>
          </Card>
        </>
      )}
    </div>
  )
}
