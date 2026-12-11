import { Link } from "react-router-dom"
import { PlugZap } from "lucide-react"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { useSystemStatus } from "@/features/system"
import { API_URL } from "@/lib/api"

export function BackendOfflineBanner() {
  const { isError } = useSystemStatus()
  if (!isError) return null
  return (
    <Alert variant="destructive" className="mx-4 mt-4 w-auto md:mx-6">
      <PlugZap />
      <AlertTitle>El backend local no está disponible</AlertTitle>
      <AlertDescription>
        La interfaz carga, pero no puede leer ni guardar datos en {API_URL}. Enciende tu PC, inicia el backend y vuelve a intentarlo.{" "}
        <Link to="/configuracion" className="underline underline-offset-2">Ver diagnóstico</Link>
      </AlertDescription>
    </Alert>
  )
}
