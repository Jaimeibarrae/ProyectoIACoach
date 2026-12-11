import { Badge } from "@/components/ui/badge"
import { useSystemStatus } from "@/features/system"
import { cn } from "@/lib/utils"

export function Dot({ state }: { state: "ok" | "bad" | "idle" }) {
  return <span aria-hidden className={cn("size-2 rounded-full", state === "ok" && "bg-ok", state === "bad" && "bg-destructive", state === "idle" && "bg-muted-foreground/50")} />
}

export function ConnectionPills() {
  const { data, isPending, isError } = useSystemStatus()
  const backend = isPending ? "idle" : isError ? "bad" : "ok"
  const ollama = !data ? "idle" : data.ollama.available ? "ok" : "bad"
  const label = (n: string, s: string) => `${n}: ${s}`
  return (
    <div className="hidden items-center gap-1.5 sm:flex" role="status" aria-live="polite">
      <Badge variant="outline" className="gap-1.5" title={label("Backend", backend === "ok" ? "conectado" : backend === "bad" ? "sin conexión" : "comprobando")}>
        <Dot state={backend} />Backend
      </Badge>
      <Badge variant="outline" className="gap-1.5" title={label("Ollama", ollama === "ok" ? "disponible" : ollama === "bad" ? "no disponible" : "desconocido")}>
        <Dot state={ollama} />Ollama
      </Badge>
    </div>
  )
}
