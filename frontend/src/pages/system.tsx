import { RefreshCw } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Badge } from "@/components/ui/badge"
import { Button } from "@/components/ui/button"
import { Skeleton } from "@/components/ui/skeleton"
import { useSystemStatus } from "@/features/system"
import { API_URL } from "@/lib/api"
import { Dot } from "@/components/layout/connection-pills"

function Row({ name, ok, detail, fix }: { name: string; ok: boolean | null; detail: string; fix?: string }) {
  return (
    <li className="flex flex-col gap-1 border-b py-3 last:border-0 sm:flex-row sm:items-start sm:gap-4">
      <span className="flex w-52 shrink-0 items-center gap-2 text-sm font-medium"><Dot state={ok === null ? "idle" : ok ? "ok" : "bad"} />{name}</span>
      <div className="flex min-w-0 flex-col gap-0.5 text-sm">
        <span className={ok === false ? "text-foreground" : "text-muted-foreground"}>{detail}</span>
        {ok === false && fix && <span className="text-xs text-muted-foreground">Cómo resolverlo: {fix}</span>}
      </div>
    </li>
  )
}

export default function SystemPage() {
  const { data, isPending, isError, error, refetch, isFetching } = useSystemStatus()
  const fmt = (d: string | null) => (d ? new Date(d).toLocaleString() : "Nunca")
  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Card>
        <CardHeader>
          <CardTitle>Estado del sistema</CardTitle>
          <CardDescription>Se actualiza cada 15 segundos. Backend consultado en {API_URL}.</CardDescription>
        </CardHeader>
        <CardContent>
          {isPending ? (
            <div className="flex flex-col gap-3">{Array.from({ length: 6 }).map((_, i) => <Skeleton key={i} className="h-8 w-full" />)}</div>
          ) : (
            <ul>
              <Row name="Interfaz" ok detail="Cargada en este navegador." />
              <Row name="Backend ASP.NET Core" ok={!isError}
                detail={isError ? (error as Error).message : `Conectado · versión ${data?.version}`}
                fix="inicia el backend (dotnet run en backend/src/CyclingCoach.Api) y comprueba VITE_API_URL y CORS." />
              {data && <>
                <Row name="PostgreSQL" ok={data.database.ok} detail={data.database.ok ? "Conectado." : (data.database.detail ?? "Sin conexión.")}
                  fix="docker compose up -d y revisa la cadena de conexión (ConnectionStrings__Default)." />
                <Row name="Ollama" ok={data.ollama.available}
                  detail={data.ollama.available ? `Versión ${data.ollama.version} · ${data.ollama.latencyMs} ms` : (data.ollama.error ?? "No disponible.")}
                  fix="inicia la aplicación Ollama o ejecuta «ollama serve»." />
                <Row name="Modelo activo" ok={data.ollama.modelInstalled}
                  detail={data.ollama.activeModel ? `${data.ollama.activeModel}${data.ollama.modelInstalled === false ? " (no instalado)" : ""}` : "Sin seleccionar."}
                  fix={`ollama pull ${data.ollama.activeModel ?? "<modelo>"}`} />
                <Row name="Última importación" ok={null} detail={fmt(data.lastImport)} />
                <Row name="Archivos almacenados" ok={null} detail={`${data.storedFiles}`} />
                <Row name="Última copia de seguridad" ok={null} detail={fmt(data.lastBackup)} />
                <Row name="Sincronización" ok={null} detail="No aplica: los datos viven solo en tu backend local." />
              </>}
            </ul>
          )}
        </CardContent>
      </Card>
      <div className="flex items-center gap-3">
        <Button variant="outline" onClick={() => refetch()} disabled={isFetching}><RefreshCw data-icon="inline-start" className={isFetching ? "animate-spin" : ""} />Comprobar ahora</Button>
        <Badge variant="secondary">Interfaz v0.1.0</Badge>
      </div>
    </div>
  )
}
