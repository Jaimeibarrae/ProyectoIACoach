import { COGGAN_ZONES, zoneWatts } from "@/lib/power-zones"

/** Escalera de zonas: cada zona con su rango en W calculado a partir del FTP vigente. */
export function ZoneLadder({ ftp }: { ftp: number }) {
  return (
    <ol className="flex flex-col gap-1.5" aria-label="Zonas de potencia">
      {COGGAN_ZONES.map((z) => {
        const w = zoneWatts(z, ftp)
        const width = 22 + z.id * 11
        return (
          <li key={z.id} className="grid grid-cols-[2rem_1fr_auto] items-center gap-3 text-sm">
            <span className="tnum font-mono text-xs text-muted-foreground">Z{z.id}</span>
            <div className="flex min-w-0 items-center gap-3">
              <span className="h-2 shrink-0 rounded-full" style={{ width: `${width}%`, maxWidth: "55%", background: `var(--zone-${z.id})` }} aria-hidden />
              <span className="truncate text-muted-foreground">{z.name}</span>
            </div>
            <span className="tnum font-mono text-xs">{w.max === null ? `>${w.min - 1}` : `${w.min}–${w.max}`} W</span>
          </li>
        )
      })}
    </ol>
  )
}
