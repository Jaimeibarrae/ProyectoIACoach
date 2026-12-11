import type { LucideIcon } from "lucide-react"

/** Marco de gráfica sin datos: ejes fantasma + explicación de qué la alimentará. */
export function ChartEmpty({ icon: Icon, title, needs }: { icon: LucideIcon; title: string; needs: string }) {
  return (
    <div className="relative flex h-44 items-center justify-center rounded-md border border-dashed">
      <svg className="absolute inset-3 text-border" width="calc(100% - 24px)" height="calc(100% - 24px)" aria-hidden>
        {[0.25, 0.5, 0.75].map((y) => <line key={y} x1="0" x2="100%" y1={`${y * 100}%`} y2={`${y * 100}%`} stroke="currentColor" strokeDasharray="3 5" />)}
      </svg>
      <div className="relative flex max-w-[16rem] flex-col items-center gap-1 text-center">
        <Icon className="size-5 text-muted-foreground" aria-hidden />
        <p className="text-sm font-medium">{title}</p>
        <p className="text-xs text-muted-foreground">{needs}</p>
      </div>
    </div>
  )
}
