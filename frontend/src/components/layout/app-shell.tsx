import { NavLink, Outlet, useLocation } from "react-router-dom"
import { Moon, Sun, Bike } from "lucide-react"
import {
  Sidebar, SidebarContent, SidebarGroup, SidebarGroupContent, SidebarGroupLabel,
  SidebarHeader, SidebarInset, SidebarMenu, SidebarMenuButton, SidebarMenuItem,
  SidebarProvider, SidebarTrigger,
} from "@/components/ui/sidebar"
import { Button } from "@/components/ui/button"
import { Separator } from "@/components/ui/separator"
import { useTheme } from "@/components/theme-provider"
import { NAV } from "@/lib/nav"
import { ConnectionPills } from "@/components/layout/connection-pills"
import { BackendOfflineBanner } from "@/components/layout/backend-offline-banner"

function ThemeToggle() {
  const { theme, setTheme } = useTheme()
  const dark = theme === "dark"
  return (
    <Button variant="ghost" size="icon" aria-label={dark ? "Cambiar a modo claro" : "Cambiar a modo oscuro"}
      onClick={() => setTheme(dark ? "light" : "dark")}>
      {dark ? <Sun /> : <Moon />}
    </Button>
  )
}

export function AppShell() {
  const { pathname } = useLocation()
  const current = NAV.flatMap((g) => g.items).find((i) => (i.to === "/" ? pathname === "/" : pathname.startsWith(i.to)))
  return (
    <SidebarProvider>
      <Sidebar collapsible="icon">
        <SidebarHeader>
          <div className="flex items-center gap-2 px-2 py-1.5">
            <span className="flex size-8 shrink-0 items-center justify-center rounded-md bg-primary text-primary-foreground">
              <Bike className="size-5" aria-hidden />
            </span>
            <div className="flex min-w-0 flex-col leading-tight group-data-[collapsible=icon]:hidden">
              <span className="truncate text-sm font-semibold">Cycling Coach</span>
              <span className="text-xs text-muted-foreground">AI · ruta</span>
            </div>
          </div>
        </SidebarHeader>
        <SidebarContent>
          {NAV.map((g) => (
            <SidebarGroup key={g.label}>
              <SidebarGroupLabel>{g.label}</SidebarGroupLabel>
              <SidebarGroupContent>
                <SidebarMenu>
                  {g.items.map((item) => (
                    <SidebarMenuItem key={item.to}>
                      <SidebarMenuButton asChild tooltip={item.title}
                        isActive={item.to === "/" ? pathname === "/" : pathname.startsWith(item.to)}>
                        <NavLink to={item.to}>
                          <item.icon />
                          <span>{item.title}</span>
                        </NavLink>
                      </SidebarMenuButton>
                    </SidebarMenuItem>
                  ))}
                </SidebarMenu>
              </SidebarGroupContent>
            </SidebarGroup>
          ))}
        </SidebarContent>
      </Sidebar>
      <SidebarInset>
        <header className="sticky top-0 z-10 flex h-14 items-center gap-3 border-b bg-background/85 px-4 backdrop-blur">
          <SidebarTrigger aria-label="Mostrar u ocultar menú" />
          <Separator orientation="vertical" className="h-5" />
          <h1 className="text-sm font-medium">{current?.title ?? "Cycling Coach AI"}</h1>
          <div className="ml-auto flex items-center gap-2">
            <ConnectionPills />
            <ThemeToggle />
          </div>
        </header>
        <BackendOfflineBanner />
        <div className="flex-1 p-4 md:p-6"><Outlet /></div>
      </SidebarInset>
    </SidebarProvider>
  )
}
