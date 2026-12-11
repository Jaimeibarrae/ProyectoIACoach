import { useMemo, useState } from "react"
import { Link } from "react-router-dom"
import { Activity, CircleAlert, Gauge, HeartPulse, Scale, Zap, type LucideIcon } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Skeleton } from "@/components/ui/skeleton"
import { useHistory, type HistoryFilter, type HistoryItem } from "@/features/history"
import type { MetricMethod, MetricType } from "@/features/athlete"

const METRIC: Record<MetricType, { label: string; unit: string; icon: LucideIcon }> = {
  FtpWatts: { label: "FTP", unit: "W", icon: Gauge },
  WeightKg: { label: "Peso", unit: "kg", icon: Scale },
  MaxHeartRate: { label: "FC máxima", unit: "lpm", icon: HeartPulse },
  ThresholdHeartRate: { label: "FC umbral", unit: "lpm", icon: HeartPulse },
  MaxPowerWatts: { label: "Potencia máxima", unit: "W", icon: Zap },
}
const METHOD: Record<MetricMethod, string> = { manual: "manual", test20: "test de 20 min", ramp: "test de rampa", estimated: "estimado", imported: "importado" }
const FILTERS: { key: HistoryFilter; label: string }[] = [{ key: "all", label: "Todo" }, { key: "activity", label: "Actividades" }, { key: "metric", label: "Métricas" }]

const hm = (s: number) => `${Math.floor(s / 3600)} h ${String(Math.floor((s % 3600) / 60)).padStart(2, "0")} min`
const monthKey = (iso: string) => new Date(iso).toLocaleDateString("es", { month: "long", year: "numeric", timeZone: "UTC" })

function Row({ item }: { item: HistoryItem }) {
  const date = new Date(item.date).toLocaleDateString("es", { day: "numeric", month: "short", timeZone: "UTC" })
  if (item.kind === "activity" && item.activity) {
    const a = item.activity
    const bits = [hm(a.durationSeconds), a.distanceMeters !== null ? `${(a.distanceMeters / 1000).toFixed(1)} km` : null, a.avgPowerWatts !== null ? `${a.avgPowerWatts} W medios` : null].filter(Boolean)
    return (
      <Entry icon={Activity} date={date} title={<Link to={`/actividades/${item.id}`} className="font-medium hover:underline">{a.name}</Link>} detail={bits.join(" · ")} />
    )
  }
  const m = item.metric!
  const meta = METRIC[m.type]
  return (
    <Entry icon={meta.icon} date={date}
      title={<span><span className="font-medium">{meta.label}</span> registrado: <span className="tabular-nums">{m.value} {meta.unit}</span></span>}
      detail={`Método ${METHOD[m.method]}${m.notes ? ` · ${m.notes}` : ""}`}
      badge={m.isProvisional ? "Provisional" : undefined} />
  )
}

function Entry({ icon: Icon, date, title, detail, badge }: { icon: LucideIcon; date: string; title: React.ReactNode; detail: string; badge?: string }) {
  return (
    <li className="flex items-start gap-3 border-b py-3 last:border-0">
      <span className="mt-0.5 flex size-8 shrink-0 items-center justify-center rounded-full bg-muted"><Icon className="size-4 text-muted-foreground" aria-hidden /></span>
      <div className="flex min-w-0 flex-1 flex-col gap-0.5 text-sm">
        <span className="flex flex-wrap items-center gap-2">{title}{badge && <Badge variant="outline">{badge}</Badge>}</span>
        <span className="text-xs text-muted-foreground">{detail}</span>
      </div>
      <time className="shrink-0 text-xs text-muted-foreground">{date}</time>
    </li>
  )
}

export default function HistoryPage() {
  const [filter, setFilter] = useState<HistoryFilter>("all")
  const { data, isPending, isError, error } = useHistory(filter)

  const groups = useMemo(() => {
    const g = new Map<string, HistoryItem[]>()
    for (const it of data ?? []) { const k = monthKey(it.date); g.set(k, [...(g.get(k) ?? []), it]) }
    return [...g]
  }, [data])

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>Historial</CardTitle>
          <CardDescription>Actividades importadas y valores de FTP, peso y frecuencias, de más reciente a más antiguo. Las actividades usan la fecha de la salida; las métricas, su fecha efectiva.</CardDescription>
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <div className="flex gap-2" role="group" aria-label="Filtrar historial">
            {FILTERS.map((f) => <Button key={f.key} size="sm" variant={filter === f.key ? "default" : "outline"} aria-pressed={filter === f.key} onClick={() => setFilter(f.key)}>{f.label}</Button>)}
          </div>
          {isPending && <Skeleton className="h-40 w-full" />}
          {isError && <Alert variant="destructive"><CircleAlert /><AlertTitle>No se pudo cargar el historial</AlertTitle><AlertDescription>{(error as Error).message}</AlertDescription></Alert>}
          {data && data.length === 0 && <p className="py-8 text-center text-sm text-muted-foreground">Aún no hay nada que mostrar. Importa actividades o registra métricas en tu perfil.</p>}
          {groups.map(([month, items]) => (
            <section key={month}>
              <h2 className="mb-1 text-xs font-medium tracking-wide text-muted-foreground uppercase">{month}</h2>
              <ul>{items.map((it) => <Row key={`${it.kind}-${it.id}`} item={it} />)}</ul>
            </section>
          ))}
        </CardContent>
      </Card>
    </div>
  )
}
