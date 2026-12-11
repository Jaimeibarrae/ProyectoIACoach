import { Download } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Button } from "@/components/ui/button"
import { API_URL } from "@/lib/api"

const ITEMS = [
  { href: "/api/export/activities.csv", title: "Actividades (CSV)", text: "Resumen de cada salida: duración, distancia, potencia, NP, FC…" },
  { href: "/api/export/metrics.csv", title: "Métricas (CSV)", text: "Historial de FTP, peso y frecuencias con fecha y método." },
  { href: "/api/export/wellness.csv", title: "Bienestar (CSV)", text: "Tus registros diarios de sueño, fatiga y estrés." },
  { href: "/api/export/calendar.ics", title: "Calendario (.ics)", text: "Tus sesiones planificadas, para importarlas en Google, Apple u Outlook Calendar." },
  { href: "/api/export/backup.json", title: "Copia completa (JSON)", text: "Perfil, métricas, actividades, planes, bienestar y conversaciones. Sin las muestras segundo a segundo." },
  { href: "/api/export/backup.json?samples=true", title: "Copia completa con muestras (JSON)", text: "Incluye todas las muestras segundo a segundo. Puede pesar decenas de MB." },
]

export default function ExportPage() {
  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Card>
        <CardHeader><CardTitle>Exportar tus datos</CardTitle><CardDescription>Son tuyos: descárgalos en formatos abiertos cuando quieras. Para una copia de seguridad restaurable de la base de datos usa <code>scripts/backup.ps1</code>.</CardDescription></CardHeader>
        <CardContent className="flex flex-col">
          {ITEMS.map((i) => (
            <div key={i.href} className="flex flex-wrap items-center gap-3 border-b py-3 last:border-0">
              <div className="min-w-0 flex-1"><div className="font-medium">{i.title}</div><div className="text-sm text-muted-foreground">{i.text}</div></div>
              <Button variant="outline" size="sm" asChild><a href={`${API_URL}${i.href}`} download><Download /> Descargar</a></Button>
            </div>
          ))}
          <p className="pt-3 text-xs text-muted-foreground">La exportación de las muestras de una actividad concreta está en su pantalla de detalle. Los CSV usan punto decimal y se abren bien en Excel y Google Sheets.</p>
        </CardContent>
      </Card>
    </div>
  )
}
