import { Link } from "react-router-dom"
import { Activity, Bot, CalendarClock, Gauge, LineChart, Scale, TriangleAlert, Upload } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Kpi } from "@/components/dashboard/kpi"
import { ZoneLadder } from "@/components/dashboard/zone-ladder"
import { ChartEmpty } from "@/components/dashboard/chart-empty"
import { useSystemStatus } from "@/features/system"
import { useLoad, usePowerCurve } from "@/features/analysis"
import { useActivities } from "@/features/activities"
import { TYPE_LABEL, useWorkouts } from "@/features/planning"
import { useAssessment } from "@/features/recovery"
import { StepsProfile, fmtMin } from "@/components/planning/steps"
import { addDays, fmtDate, todayISO } from "@/lib/time"
import { LoadChart, PowerCurveChart } from "@/components/analysis/charts"
import { useAthlete, useMetricHistory, type Metric, type MetricMethod, type MetricType } from "@/features/athlete"

const METHOD_LABEL: Record<MetricMethod, string> = { manual: "manual", test20: "test de 20 min", ramp: "test de rampa", estimated: "estimado", imported: "importado" }

export default function DashboardPage() {
  const { data: sys } = useSystemStatus()
  const { data: athlete } = useAthlete()
  const { data: load } = useLoad(90)
  const { data: acts } = useActivities()
  const { data: upcoming } = useWorkouts(todayISO(), addDays(todayISO(), 7))
  const { data: assess } = useAssessment()
  const nextWorkout = upcoming?.find((w) => w.status === "planned" || w.status === "missed" && w.date === todayISO())
  const { data: curve } = usePowerCurve(90)
  const { data: ftpHistory } = useMetricHistory("FtpWatts")
  const { data: weightHistory } = useMetricHistory("WeightKg")
  const cur = (t: MetricType): Metric | undefined => athlete?.currentMetrics.find((m) => m.type === t)
  const ftp = cur("FtpWatts")
  const weight = cur("WeightKg")
  const maxPower = cur("MaxPowerWatts")
  const wkg = ftp && weight ? (ftp.value / weight.value).toFixed(2) : null
  const alerts: { title: string; text: string }[] = []
  if (athlete === null) alerts.push({ title: "Aún no tienes perfil", text: "Crea tu perfil para ver tu FTP, zonas y W/kg." })
  else if (athlete && !ftp) alerts.push({ title: "Falta tu FTP", text: "Regístralo en el perfil para calcular tus zonas de potencia." })
  if (sys && !sys.database.ok) alerts.push({ title: "PostgreSQL desconectado", text: "Los datos no se pueden guardar. Inicia el contenedor con docker compose up -d." })
  if (sys && !sys.ollama.available) alerts.push({ title: "Ollama no disponible", text: "El AI Coach está desactivado; métricas y calendario siguen funcionando." })
  if (weight?.isProvisional) alerts.push({ title: "Peso sin confirmar", text: `Los W/kg usan ${weight.value} kg provisionales. Confírmalo en el perfil para que sean fiables.` })

  return (
    <div className="mx-auto flex w-full max-w-7xl flex-col gap-6">
      <div className="grid gap-6 lg:grid-cols-[minmax(0,5fr)_minmax(0,4fr)]">
        <Card>
          <CardHeader>
            <CardTitle className="flex items-center gap-2">Umbral y zonas {ftp?.isProvisional && <Badge variant="outline">Sin confirmar</Badge>}</CardTitle>
            <CardDescription>{ftp ? `FTP ${METHOD_LABEL[ftp.method]} · ${ftp.effectiveDate}.` : "Registra tu FTP en el perfil para calcular las zonas."}</CardDescription>
          </CardHeader>
          <CardContent className="flex flex-col gap-6">
            <div className="grid grid-cols-3 gap-4">
              <Kpi label="FTP actual" value={ftp?.value ?? null} unit="W" hint="Umbral funcional" />
              <Kpi label="Potencia relativa" value={wkg} unit="W/kg" hint={weight ? `con ${weight.value} kg${weight.isProvisional ? " (provisional)" : ""}` : "Requiere FTP y peso"} />
              <Kpi label="Potencia máxima" value={maxPower?.value ?? null} unit="W" hint={maxPower ? "Registrada en el perfil" : "Sin registrar"} />
            </div>
            {ftp
              ? <ZoneLadder ftp={ftp.value} />
              : <ChartEmpty icon={Gauge} title="Sin zonas de potencia" needs="Registra tu FTP en el perfil." />}
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <CardTitle>Carga de entrenamiento</CardTitle>
            <CardDescription>Indicadores matemáticos de carga, no mediciones de fatiga fisiológica.</CardDescription>
          </CardHeader>
          <CardContent className="flex flex-col gap-6">
            <div className="grid grid-cols-3 gap-4">
              <Kpi label="CTL · forma" value={load?.current?.ctl ?? null} hint="Media 42 días" />
              <Kpi label="ATL · fatiga" value={load?.current?.atl ?? null} hint="Media 7 días" />
              <Kpi label="TSB · balance" value={load?.current?.tsb ?? null} hint="CTL ayer − ATL hoy" />
            </div>
            {load?.hasData
              ? <LoadChart data={load.series} />
              : <ChartEmpty icon={LineChart} title="Aún no hay carga calculada" needs="Importa actividades con potencia y registra tu FTP (con fecha anterior a tus salidas)." />}
          </CardContent>
        </Card>
      </div>

      <Card>
        <CardHeader><CardTitle>Esta semana</CardTitle><CardDescription>Lunes a domingo, hora local.</CardDescription></CardHeader>
        <CardContent className="grid grid-cols-2 gap-4 sm:grid-cols-4">
          <Kpi label="TSS semanal" value={load?.week && load.hasData ? load.week.tss : null} hint="Basado en potencia" />
          <Kpi label="Tiempo" value={load?.week && load.week.activities > 0 ? (load.week.durationSeconds / 3600).toFixed(1) : null} unit="h" hint="Entrenamiento" />
          <Kpi label="Distancia" value={load?.week?.distanceMeters != null ? (load.week.distanceMeters / 1000).toFixed(1) : null} unit="km" hint="Acumulada" />
          <Kpi label="Desnivel" value={load?.week?.elevationGainMeters ?? null} unit="m" hint="Positivo acumulado" />
        </CardContent>
      </Card>

      <div className="grid gap-6 md:grid-cols-2 xl:grid-cols-3">
        <Card>
          <CardHeader><CardTitle className="flex items-center gap-2"><Gauge className="size-4 text-muted-foreground" aria-hidden />Curva de potencia</CardTitle><CardDescription>Mejores esfuerzos de 5 s a 60 min (90 días).</CardDescription></CardHeader>
          <CardContent>{curve && curve.points.length > 0
            ? <PowerCurveChart points={curve.points} ftp={ftp?.value} />
            : <ChartEmpty icon={Gauge} title="Sin esfuerzos registrados" needs="Se calcula a partir de las muestras de tus actividades." />}</CardContent>
        </Card>
        <Card>
          <CardHeader><CardTitle className="flex items-center gap-2"><Scale className="size-4 text-muted-foreground" aria-hidden />Evolución de FTP y peso</CardTitle><CardDescription>Cada cambio conserva fecha y método.</CardDescription></CardHeader>
          <CardContent>{(ftpHistory?.length ?? 0) >= 2 || (weightHistory?.length ?? 0) >= 2 ? (
              <ul className="flex flex-col gap-1 text-sm tabular-nums">
                {[["FTP", "W", ftpHistory], ["Peso", "kg", weightHistory]].map(([label, unit, h]) => {
                  const rows = h as Metric[] | undefined
                  if (!rows || rows.length < 2) return null
                  const [last, first] = [rows[0], rows[rows.length - 1]]
                  const d = last.value - first.value
                  return <li key={label as string}><span className="text-muted-foreground">{label as string}:</span> {first.value} → {last.value} {unit as string} <span className="text-muted-foreground">({d > 0 ? "+" : ""}{+d.toFixed(1)}, {rows.length} registros)</span></li>
                })}
              </ul>
            ) : <ChartEmpty icon={Scale} title="Sin evolución todavía" needs="Verás la evolución cuando haya al menos dos valores de FTP o peso." />}</CardContent>
        </Card>
        <Card>
          <CardHeader><CardTitle className="flex items-center gap-2"><Activity className="size-4 text-muted-foreground" aria-hidden />Últimas actividades</CardTitle></CardHeader>
          <CardContent>
            {acts && acts.items.length > 0 ? (
              <ul className="flex flex-col text-sm">
                {acts.items.slice(0, 5).map((a) => (
                  <li key={a.id} className="flex items-baseline justify-between gap-3 border-b py-2 last:border-0">
                    <Link to={`/actividades/${a.id}`} className="min-w-0 truncate font-medium hover:underline">{a.name}</Link>
                    <span className="shrink-0 text-xs text-muted-foreground tabular-nums">{new Date(a.startTimeUtc).toLocaleDateString("es")} · {a.distanceMeters != null ? `${(a.distanceMeters / 1000).toFixed(0)} km` : `${Math.round(a.durationSeconds / 60)} min`}</span>
                  </li>
                ))}
              </ul>
            ) : <ChartEmpty icon={Upload} title="Todavía no has importado nada" needs="Importa archivos FIT, TCX o CSV en Actividades." />}
          </CardContent>
        </Card>
      </div>

      <div className="grid gap-6 md:grid-cols-2">
        <Card>
          <CardHeader><CardTitle className="flex items-center gap-2"><CalendarClock className="size-4 text-muted-foreground" aria-hidden />Próximo entrenamiento</CardTitle></CardHeader>
          <CardContent className="flex flex-col gap-2 text-sm">
            {nextWorkout ? (
              <>
                <div className="flex flex-wrap items-baseline gap-2"><span className="font-medium">{nextWorkout.name}</span><span className="text-xs text-muted-foreground">{TYPE_LABEL[nextWorkout.type]} · {fmtDate(nextWorkout.date, { weekday: "long", day: "numeric", month: "short" })} · {fmtMin(nextWorkout.durationSeconds)} · TSS ~{nextWorkout.estimatedTss}</span></div>
                {nextWorkout.steps.length > 0 && <StepsProfile steps={nextWorkout.steps} />}
              </>
            ) : <p className="text-muted-foreground">No hay sesiones pendientes en los próximos 7 días.</p>}
            <Button variant="outline" size="sm" className="self-start" asChild><Link to="/calendario">Abrir calendario</Link></Button>
          </CardContent>
        </Card>
        <Card>
          <CardHeader>
            <CardTitle className="flex items-center gap-2"><Bot className="size-4 text-muted-foreground" aria-hidden />AI Coach</CardTitle>
            <CardDescription>
              {!sys
                ? "Comprobando conexión con Ollama…"
                : sys.ollama.available
                  ? `Ollama ${sys.ollama.version} conectado · modelo ${sys.ollama.activeModel ?? "sin seleccionar"}`
                  : "Ollama desconectado. El resto de la aplicación funciona con normalidad."}
            </CardDescription>
          </CardHeader>
          <CardContent className="flex flex-col gap-3 text-sm text-muted-foreground">
            {assess && assess.level !== "Unknown" && <p className="text-foreground"><span className="font-medium">Recuperación:</span> {assess.suggestion} <Link className="underline" to="/recuperacion">Ver detalle</Link></p>}
            {assess?.level === "Unknown" && <p>Registra cómo te sientes en <Link className="underline" to="/recuperacion">Recuperación</Link> para obtener una valoración.</p>}
            <p>El coach explica números calculados por el sistema; no los inventa.</p>
            <div className="flex gap-2"><Button size="sm" asChild><Link to="/ai-coach">Hablar con el coach</Link></Button><Button variant="outline" size="sm" asChild><Link to="/configuracion">Estado de servicios</Link></Button></div>
          </CardContent>
        </Card>
      </div>

      {alerts.length > 0 && (
        <section aria-label="Alertas" className="flex flex-col gap-3">
          {alerts.map((a) => (
            <Alert key={a.title}><TriangleAlert /><AlertTitle>{a.title}</AlertTitle><AlertDescription>{a.text}</AlertDescription></Alert>
          ))}
        </section>
      )}
    </div>
  )
}
