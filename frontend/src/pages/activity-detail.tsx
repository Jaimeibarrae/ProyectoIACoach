import { useMemo } from "react"
import { Link, useParams } from "react-router-dom"
import { ArrowLeft, CircleAlert } from "lucide-react"
import { Area, AreaChart, CartesianGrid, Line, LineChart, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Skeleton } from "@/components/ui/skeleton"
import { Kpi } from "@/components/dashboard/kpi"
import { downsample, useActivity, type Sample } from "@/features/activities"
import { API_URL } from "@/lib/api"

const hms = (s: number) => `${Math.floor(s / 3600)}:${String(Math.floor((s % 3600) / 60)).padStart(2, "0")}:${String(Math.round(s % 60)).padStart(2, "0")}`
const tick = (s: number) => (s >= 3600 ? `${(s / 3600).toFixed(1)} h` : `${Math.round(s / 60)} min`)

function Channel({ title, unit, data, field, color, area }: {
  title: string; unit: string; data: Sample[]; field: keyof Sample; color: string; area?: boolean
}) {
  const has = data.some((d) => d[field] !== null)
  const Chart = area ? AreaChart : LineChart
  return (
    <Card>
      <CardHeader><CardTitle>{title}</CardTitle></CardHeader>
      <CardContent>
        {!has ? (
          <p className="py-8 text-center text-sm text-muted-foreground">El archivo no incluye {title.toLowerCase()}.</p>
        ) : (
          <div className="h-48 w-full" role="img" aria-label={`Gráfica de ${title.toLowerCase()} a lo largo de la actividad`}>
            <ResponsiveContainer>
              <Chart data={data} syncId="activity" margin={{ top: 4, right: 8, bottom: 0, left: 0 }}>
                <CartesianGrid strokeDasharray="3 3" stroke="var(--border)" vertical={false} />
                <XAxis dataKey="elapsedSeconds" tickFormatter={tick} tick={{ fontSize: 11 }} minTickGap={40} />
                <YAxis width={44} tick={{ fontSize: 11 }} domain={area ? ["dataMin - 5", "dataMax + 5"] : [0, "auto"]} tickFormatter={(v) => String(Math.round(v))} />
                <Tooltip
                  labelFormatter={(v) => hms(Number(v))}
                  formatter={(v) => [`${Math.round(Number(v))} ${unit}`, title]}
                  contentStyle={{ background: "var(--popover)", border: "1px solid var(--border)", borderRadius: 8, fontSize: 12 }}
                />
                {area
                  ? <Area type="monotone" dataKey={field} stroke={color} fill={color} fillOpacity={0.15} strokeWidth={1.5} dot={false} connectNulls isAnimationActive={false} />
                  : <Line type="monotone" dataKey={field} stroke={color} strokeWidth={1.5} dot={false} connectNulls isAnimationActive={false} />}
              </Chart>
            </ResponsiveContainer>
          </div>
        )}
      </CardContent>
    </Card>
  )
}

export default function ActivityDetailPage() {
  const { id } = useParams()
  const { data, isPending, isError, error } = useActivity(id)
  const series = useMemo(() => downsample(data?.samples ?? []), [data])

  return (
    <div className="mx-auto flex w-full max-w-5xl flex-col gap-6">
      <div className="flex items-center justify-between">
        <Button variant="ghost" size="sm" asChild><Link to="/actividades"><ArrowLeft /> Actividades</Link></Button>
        {id && <Button variant="outline" size="sm" asChild><a href={`${API_URL}/api/export/activities/${id}/samples.csv`} download>Exportar muestras (CSV)</a></Button>}
      </div>
      {isPending && <Skeleton className="h-96 w-full" />}
      {isError && <Alert variant="destructive"><CircleAlert /><AlertTitle>No se pudo cargar la actividad</AlertTitle><AlertDescription>{(error as Error).message}</AlertDescription></Alert>}
      {data && (() => {
        const a = data.activity
        return (
          <>
            <Card>
              <CardHeader>
                <CardTitle className="flex flex-wrap items-center gap-2">{a.name} <Badge variant="outline" className="uppercase">{a.sourceFormat}</Badge></CardTitle>
                <CardDescription>{new Date(a.startTimeUtc).toLocaleString()} · {a.sourceFileName} · {data.samples.length} muestras</CardDescription>
              </CardHeader>
              <CardContent className="grid grid-cols-2 gap-4 sm:grid-cols-4">
                <Kpi label="Duración" value={hms(a.durationSeconds)} hint="Tiempo total" />
                <Kpi label="Distancia" value={a.distanceMeters === null ? null : (a.distanceMeters / 1000).toFixed(1)} unit="km" hint="Acumulada" />
                <Kpi label="Desnivel +" value={a.elevationGainMeters} unit="m" hint="Positivo acumulado" />
                <Kpi label="Cadencia media" value={a.avgCadence} unit="rpm" hint="Sin ceros" />
                <Kpi label="Potencia media" value={a.avgPowerWatts} unit="W" hint="Incluye paradas" />
                <Kpi label="Potencia máx." value={a.maxPowerWatts} unit="W" hint="Pico instantáneo" />
                <Kpi label="FC media" value={a.avgHeartRate} unit="lpm" hint="Sin ceros" />
                <Kpi label="FC máx." value={a.maxHeartRate} unit="lpm" hint="Pico" />
                <Kpi label="Potencia normalizada" value={data.analysis.normalizedPowerWatts} unit="W" hint="NP, media móvil 30 s" />
                <Kpi label="Factor de intensidad" value={data.analysis.intensityFactor} hint={data.analysis.ftpUsed ? `NP / FTP ${data.analysis.ftpUsed} W` : "Requiere FTP registrado"} />
                <Kpi label="TSS" value={data.analysis.tss} hint={data.analysis.ftpUsed ? "Carga de la sesión" : "Requiere FTP registrado"} />
                {data.analysis.hrTssEstimated !== null && <Kpi label="hrTSS (estimado)" value={data.analysis.hrTssEstimated} hint={`Por FC, umbral ${data.analysis.thresholdHrUsed} lpm · no entra en CTL`} />}
              </CardContent>
            </Card>
            <Channel title="Potencia" unit="W" data={series} field="powerWatts" color="var(--chart-1)" />
            <Channel title="Frecuencia cardíaca" unit="lpm" data={series} field="heartRate" color="var(--chart-2)" />
            <Channel title="Altitud" unit="m" data={series} field="altitudeMeters" color="var(--chart-3)" area />
            <p className="text-xs text-muted-foreground">Las gráficas se suavizan promediando tramos cuando hay más de 600 muestras; los valores de las tarjetas usan los datos completos.</p>
          </>
        )
      })()}
    </div>
  )
}
