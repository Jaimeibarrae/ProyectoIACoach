import { Link } from "react-router-dom"
import { CircleAlert, LineChart } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Skeleton } from "@/components/ui/skeleton"
import { Kpi } from "@/components/dashboard/kpi"
import { ChartEmpty } from "@/components/dashboard/chart-empty"
import { LoadChart } from "@/components/analysis/charts"
import { useLoad } from "@/features/analysis"

export default function PerformancePage() {
  const { data, isPending, isError, error } = useLoad(120)
  return (
    <div className="mx-auto flex w-full max-w-5xl flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>Carga de entrenamiento · 120 días</CardTitle>
          <CardDescription>Indicadores matemáticos calculados con tu potencia y tu FTP. No son mediciones de fatiga fisiológica.</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-6">
          {isPending && <Skeleton className="h-64 w-full" />}
          {isError && <Alert variant="destructive"><CircleAlert /><AlertTitle>No se pudo calcular la carga</AlertTitle><AlertDescription>{(error as Error).message}</AlertDescription></Alert>}
          {data && (
            <>
              <div className="grid grid-cols-3 gap-4">
                <Kpi label="CTL · forma" value={data.current?.ctl ?? null} hint="Media exponencial 42 días" />
                <Kpi label="ATL · fatiga" value={data.current?.atl ?? null} hint="Media exponencial 7 días" />
                <Kpi label="TSB · balance" value={data.current?.tsb ?? null} hint="CTL ayer − ATL hoy" />
              </div>
              {data.hasData ? <LoadChart data={data.series} /> : <ChartEmpty icon={LineChart} title="Aún no hay carga calculada" needs="Importa actividades con potencia y registra tu FTP en el perfil." />}
              {data.activitiesWithoutTss > 0 && (
                <Alert><CircleAlert /><AlertTitle>{data.activitiesWithoutTss} {data.activitiesWithoutTss === 1 ? "actividad no cuenta" : "actividades no cuentan"} en la carga</AlertTitle>
                  <AlertDescription>Les falta potencia o no hay un FTP registrado en su fecha o antes. Registra tu FTP en <Link className="underline" to="/perfil">Perfil</Link> con una fecha anterior a tus salidas.</AlertDescription></Alert>
              )}
              <p className="text-xs text-muted-foreground">CTL y ATL parten de 0 en tu primera actividad con TSS, así que los primeros valores subestiman tu forma real. Los días sin entrenar cuentan como TSS 0.</p>
            </>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
