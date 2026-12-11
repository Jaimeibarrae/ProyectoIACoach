import {
  Activity, BedDouble, Bot, CalendarDays, CalendarRange, Dumbbell, Gauge, History,
  LayoutDashboard, LineChart, Download, Settings, UserRound, type LucideIcon,
} from "lucide-react"

export interface NavItem { title: string; to: string; icon: LucideIcon }

export const NAV: { label: string; items: NavItem[] }[] = [
  { label: "Resumen", items: [
    { title: "Dashboard", to: "/", icon: LayoutDashboard },
    { title: "Calendario", to: "/calendario", icon: CalendarDays },
  ]},
  { label: "Entrenar", items: [
    { title: "Entrenamientos", to: "/entrenamientos", icon: Dumbbell },
    { title: "Plan de entrenamiento", to: "/plan", icon: CalendarRange },
    { title: "AI Coach", to: "/ai-coach", icon: Bot },
  ]},
  { label: "Analizar", items: [
    { title: "Actividades", to: "/actividades", icon: Activity },
    { title: "Rendimiento", to: "/rendimiento", icon: LineChart },
    { title: "Perfil de potencia", to: "/perfil-potencia", icon: Gauge },
    { title: "Recuperación", to: "/recuperacion", icon: BedDouble },
    { title: "Historial", to: "/historial", icon: History },
  ]},
  { label: "Cuenta", items: [
    { title: "Perfil del ciclista", to: "/perfil", icon: UserRound },
    { title: "Exportar datos", to: "/exportar", icon: Download },
    { title: "Configuración y estado", to: "/configuracion", icon: Settings },
  ]},
]
