import { useQuery } from "@tanstack/react-query"
import { api } from "@/lib/api"

export interface SystemStatus {
  version: string
  backend: { ok: boolean; detail: string | null }
  database: { ok: boolean; detail: string | null }
  ollama: {
    available: boolean
    version: string | null
    latencyMs: number
    error: string | null
    activeModel: string | null
    modelInstalled: boolean | null
  }
  lastImport: string | null
  storedFiles: number
  lastBackup: string | null
  serverTimeUtc: string
}

export function useSystemStatus() {
  return useQuery({
    queryKey: ["system-status"],
    queryFn: () => api<SystemStatus>("/api/system/status"),
    refetchInterval: 15_000,
    retry: false,
  })
}
