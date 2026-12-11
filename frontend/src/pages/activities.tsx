import { useRef, useState, type DragEvent } from "react"
import { Link } from "react-router-dom"
import { CircleAlert, CircleCheck, CopyCheck, Trash2, Upload } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { Skeleton } from "@/components/ui/skeleton"
import { ApiError } from "@/lib/api"
import { useActivities, useDeleteActivity, useImportActivities } from "@/features/activities"
import { useAthlete } from "@/features/athlete"
import { cn } from "@/lib/utils"

const ACCEPT = [".fit", ".tcx", ".csv"]
const hms = (s: number) => `${Math.floor(s / 3600)}:${String(Math.floor((s % 3600) / 60)).padStart(2, "0")}:${String(s % 60).padStart(2, "0")}`
const dash = (v: number | null, f: (n: number) => string) => (v === null ? "—" : f(v))

function Dropzone() {
  const input = useRef<HTMLInputElement>(null)
  const [over, setOver] = useState(false)
  const imp = useImportActivities()
  const { data: athlete } = useAthlete()

  const send = (list: FileList | File[]) => {
    const files = Array.from(list).filter((f) => ACCEPT.some((e) => f.name.toLowerCase().endsWith(e)))
    if (files.length) imp.mutate(files)
  }
  const onDrop = (e: DragEvent) => { e.preventDefault(); setOver(false); send(e.dataTransfer.files) }
  const disabled = !athlete || imp.isPending

  return (
    <Card>
      <CardHeader>
        <CardTitle>Importar actividades</CardTitle>
        <CardDescription>Archivos FIT, TCX o CSV (máx. 30 MB cada uno). Si importas el mismo archivo dos veces, se detecta y se omite.</CardDescription>
      </CardHeader>
      <CardContent className="flex flex-col gap-4">
        {athlete === null && (
          <Alert><CircleAlert /><AlertTitle>Primero crea tu perfil</AlertTitle>
            <AlertDescription>Las actividades se asocian a tu perfil. <Link className="underline" to="/perfil">Ir a Perfil del ciclista</Link>.</AlertDescription></Alert>
        )}
        <div
          onDragOver={(e) => { e.preventDefault(); if (!disabled) setOver(true) }}
          onDragLeave={() => setOver(false)}
          onDrop={disabled ? (e) => e.preventDefault() : onDrop}
          className={cn("flex flex-col items-center gap-3 rounded-lg border border-dashed p-8 text-center transition-colors", over && "border-primary bg-accent", disabled && "opacity-60")}
        >
          <Upload className="size-6 text-muted-foreground" aria-hidden />
          <p className="text-sm text-muted-foreground">{imp.isPending ? "Importando…" : "Arrastra archivos aquí o"}</p>
          <Button variant="outline" size="sm" disabled={disabled} onClick={() => input.current?.click()}>Elegir archivos</Button>
          <input ref={input} type="file" multiple hidden accept={ACCEPT.join(",")}
            onChange={(e) => { if (e.target.files) send(e.target.files); e.target.value = "" }} />
        </div>

        {imp.error && <Alert variant="destructive"><CircleAlert /><AlertTitle>La importación falló</AlertTitle><AlertDescription>{(imp.error as ApiError).message}</AlertDescription></Alert>}
        {imp.data && (
          <ul className="flex flex-col gap-1.5 text-sm" aria-live="polite">
            {imp.data.results.map((r, i) => (
              <li key={i} className="flex items-start gap-2">
                {r.status === "imported" && <CircleCheck className="mt-0.5 size-4 shrink-0 text-emerald-600" aria-hidden />}
                {r.status === "duplicate" && <CopyCheck className="mt-0.5 size-4 shrink-0 text-muted-foreground" aria-hidden />}
                {r.status === "error" && <CircleAlert className="mt-0.5 size-4 shrink-0 text-destructive" aria-hidden />}
                <span><span className="font-medium">{r.fileName}</span> — {r.status === "imported" ? "importado" : r.message}</span>
              </li>
            ))}
          </ul>
        )}
      </CardContent>
    </Card>
  )
}

export default function ActivitiesPage() {
  const { data, isPending, isError, error } = useActivities()
  const del = useDeleteActivity()

  return (
    <div className="mx-auto flex w-full max-w-5xl flex-col gap-6">
      <Dropzone />
      <Card>
        <CardHeader>
          <CardTitle>Actividades importadas {data && <Badge variant="secondary">{data.total}</Badge>}</CardTitle>
          <CardDescription>Los valores vacíos (—) significan que el archivo no traía ese dato.</CardDescription>
        </CardHeader>
        <CardContent>
          {isPending && <Skeleton className="h-32 w-full" />}
          {isError && <Alert variant="destructive"><CircleAlert /><AlertTitle>No se pudieron cargar las actividades</AlertTitle><AlertDescription>{(error as Error).message}</AlertDescription></Alert>}
          {data && data.items.length === 0 && <p className="py-6 text-center text-sm text-muted-foreground">Todavía no has importado nada.</p>}
          {data && data.items.length > 0 && (
            <div className="overflow-x-auto">
              <table className="w-full text-sm tabular-nums">
                <thead className="text-left text-xs text-muted-foreground">
                  <tr>{["Fecha", "Nombre", "Duración", "Distancia", "Desnivel", "Pot. media", "FC media", ""].map((h) => <th key={h} className="px-2 py-2 font-medium">{h}</th>)}</tr>
                </thead>
                <tbody>
                  {data.items.map((a) => (
                    <tr key={a.id} className="border-t">
                      <td className="px-2 py-2 whitespace-nowrap">{new Date(a.startTimeUtc).toLocaleDateString()}</td>
                      <td className="max-w-56 truncate px-2 py-2" title={a.sourceFileName}><Link className="font-medium hover:underline" to={`/actividades/${a.id}`}>{a.name}</Link> <Badge variant="outline" className="ml-1 uppercase">{a.sourceFormat}</Badge></td>
                      <td className="px-2 py-2">{hms(a.durationSeconds)}</td>
                      <td className="px-2 py-2">{dash(a.distanceMeters, (n) => `${(n / 1000).toFixed(1)} km`)}</td>
                      <td className="px-2 py-2">{dash(a.elevationGainMeters, (n) => `${n} m`)}</td>
                      <td className="px-2 py-2">{dash(a.avgPowerWatts, (n) => `${n} W`)}</td>
                      <td className="px-2 py-2">{dash(a.avgHeartRate, (n) => `${n} lpm`)}</td>
                      <td className="px-2 py-2 text-right">
                        <Button variant="ghost" size="icon" aria-label={`Eliminar ${a.name}`} disabled={del.isPending}
                          onClick={() => { if (confirm(`¿Eliminar "${a.name}"? Se borran también sus muestras.`)) del.mutate(a.id) }}>
                          <Trash2 className="size-4" />
                        </Button>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}
