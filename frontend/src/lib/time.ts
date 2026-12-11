/** Minutos de desfase del navegador respecto a UTC (positivo al este). El backend lo usa para decidir qué día es "hoy". */
export const tzOffset = () => -new Date().getTimezoneOffset()

const pad = (n: number) => String(n).padStart(2, "0")
/** Fecha local como yyyy-MM-dd (toISOString daría la fecha UTC, que puede ser otro día). */
export const localISO = (d: Date) => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
export const todayISO = () => localISO(new Date())
export const addDays = (iso: string, n: number) => { const d = new Date(iso + "T00:00:00"); d.setDate(d.getDate() + n); return localISO(d) }
export const parseISO = (iso: string) => new Date(iso + "T00:00:00")
export const fmtDate = (iso: string, opts: Intl.DateTimeFormatOptions = { day: "numeric", month: "short" }) => parseISO(iso).toLocaleDateString("es", opts)
/** Lunes de la semana que contiene la fecha. */
export const mondayOf = (iso: string) => { const d = parseISO(iso); return addDays(iso, -((d.getDay() + 6) % 7)) }
