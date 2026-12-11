import { Link } from "react-router-dom"
import { CircleAlert, Gauge } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Skeleton } from "@/components/ui/skeleton"
import { ChartEmpty } from "@/components/dashboard/chart-empty"
import { PowerCurveChart, formatDuration } from "@/components/analysis/charts"
import { usePowerCurve } from "@/features/analysis"
import { useAthlete } from "@/features/athlete"

export default function PowerProfilePage() {
  const { data, isPending, isError, error } = usePowerCurve(90)
  const { data: athlete } = useAthlete()
  const ftp = athlete?.currentMetrics.find((m) => m.type === "FtpWatts")?.value
  const weight = athlete?.currentMetrics.find((m) => m.type === "WeightKg")?.value

  return (
    <div className="mx-auto flex w-full max-w-5xl flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>Perfil de potencia · últimos 90 días</CardTitle>
          <CardDescription>Mejor potencia media sostenida durante cada duración, entre todas tus actividades.</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-6">
          {isPending && <Skeleton className="h-64 w-full" />}
          {isError && <Alert variant="destructive"><CircleAlert /><AlertTitle>No se pudo calcular la curva</AlertTitle><AlertDescription>{(error as Error).message}</AlertDescription></Alert>}
          {data && data.points.length === 0 && <ChartEmpty icon={Gauge} title="Sin esfuerzos registrados" needs="Importa actividades con potencia en los últimos 90 días." />}
          {data && data.points.length > 0 && (
            <>
              <PowerCurveChart points={data.points} ftp={ftp} />
              {data.ftpSuggestion && (
                <Alert><Gauge /><AlertTitle>Sugerencia de FTP: {data.ftpSuggestion.watts} W{ftp ? ` (tu FTP registrado es ${ftp} W)` : ""}</AlertTitle>
                  <AlertDescription>{data.ftpSuggestion.basis}: {data.ftpSuggestion.best20MinWatts} W × 0,95. Es solo orientativa y no se aplica sola: si la crees acertada, regístrala en <Link className="underline" to="/perfil">Perfil</Link> con el método "estimado" o confírmala con un test.</AlertDescription></Alert>
              )}
              <div className="overflow-x-auto">
                <table className="w-full text-sm tabular-nums">
                  <thead className="text-left text-xs text-muted-foreground"><tr>{["Duración", "Potencia", weight ? "W/kg" : null, "Actividad", "Fecha"].filter(Boolean).map((h) => <th key={h} className="px-2 py-2 font-medium">{h}</th>)}</tr></thead>
                  <tbody>
                    {data.points.map((p) => (
                      <tr key={p.seconds} className="border-t">
                        <td className="px-2 py-2">{formatDuration(p.seconds)}</td>
                        <td className="px-2 py-2">{p.watts} W</td>
                        {weight && <td className="px-2 py-2">{(p.watts / weight).toFixed(2)}</td>}
                        <td className="px-2 py-2"><Link className="hover:underline" to={`/actividades/${p.activityId}`}>{p.activityName}</Link></td>
                        <td className="px-2 py-2">{new Date(p.date).toLocaleDateString("es")}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <p className="text-xs text-muted-foreground">Se analizaron {data.activitiesAnalyzed} actividades. Las duraciones más largas que tu salida más larga no aparecen. Las pausas largas cuentan como 0 W.</p>
            </>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
