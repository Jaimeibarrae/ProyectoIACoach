import { HashRouter, Route, Routes } from "react-router-dom"
import { QueryClient, QueryClientProvider } from "@tanstack/react-query"
import { TooltipProvider } from "@/components/ui/tooltip"
import { AppShell } from "@/components/layout/app-shell"
import DashboardPage from "@/pages/dashboard"
import SystemPage from "@/pages/system"
import ProfilePage from "@/pages/profile"
import ActivitiesPage from "@/pages/activities"
import ActivityDetailPage from "@/pages/activity-detail"
import PerformancePage from "@/pages/performance"
import PowerProfilePage from "@/pages/power-profile"
import HistoryPage from "@/pages/history"
import CalendarPage from "@/pages/calendar"
import WorkoutsPage from "@/pages/workouts"
import PlanPage from "@/pages/plan"
import RecoveryPage from "@/pages/recovery"
import CoachPage from "@/pages/coach"
import ExportPage from "@/pages/export"

const queryClient = new QueryClient()

export default function App() {
  return (
    <QueryClientProvider client={queryClient}>
      <TooltipProvider>
        {/* HashRouter: GitHub Pages no soporta rutas de historial del lado del servidor. */}
        <HashRouter>
          <Routes>
            <Route element={<AppShell />}>
              <Route index element={<DashboardPage />} />
              <Route path="calendario" element={<CalendarPage />} />
              <Route path="entrenamientos" element={<WorkoutsPage />} />
              <Route path="plan" element={<PlanPage />} />
              <Route path="ai-coach" element={<CoachPage />} />
              <Route path="actividades" element={<ActivitiesPage />} />
              <Route path="actividades/:id" element={<ActivityDetailPage />} />
              <Route path="rendimiento" element={<PerformancePage />} />
              <Route path="perfil-potencia" element={<PowerProfilePage />} />
              <Route path="recuperacion" element={<RecoveryPage />} />
              <Route path="historial" element={<HistoryPage />} />
              <Route path="perfil" element={<ProfilePage />} />
              <Route path="exportar" element={<ExportPage />} />
              <Route path="configuracion" element={<SystemPage />} />
            </Route>
          </Routes>
        </HashRouter>
      </TooltipProvider>
    </QueryClientProvider>
  )
}
