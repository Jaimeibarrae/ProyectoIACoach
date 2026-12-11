import type { ReactNode } from "react"
import { cn } from "@/lib/utils"

interface KpiProps {
  label: string
  value: ReactNode | null
  unit?: string
  hint: string
  className?: string
}

/** Métrica con unidad y periodo de referencia. value=null → "sin datos", nunca un número inventado. */
export function Kpi({ label, value, unit, hint, className }: KpiProps) {
  return (
    <div className={cn("flex min-w-0 flex-col gap-1", className)}>
      <span className="text-xs text-muted-foreground">{label}</span>
      <span className="flex items-baseline gap-1">
        <span className={cn("tnum font-mono text-2xl font-medium", value === null && "text-muted-foreground")}>{value ?? "—"}</span>
        {unit && value !== null && <span className="text-xs text-muted-foreground">{unit}</span>}
      </span>
      <span className="text-xs text-muted-foreground">{hint}</span>
    </div>
  )
}
