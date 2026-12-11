import { useQuery } from "@tanstack/react-query"
import { api } from "@/lib/api"
import type { MetricMethod, MetricType } from "@/features/athlete"

export interface HistoryItem {
  kind: "activity" | "metric"
  date: string
  id: string
  activity: { name: string; durationSeconds: number; distanceMeters: number | null; avgPowerWatts: number | null } | null
  metric: { type: MetricType; value: number; method: MetricMethod; isProvisional: boolean; notes: string | null } | null
}

export type HistoryFilter = "all" | "activity" | "metric"

export function useHistory(filter: HistoryFilter) {
  return useQuery({
    queryKey: ["history", filter],
    queryFn: () => api<HistoryItem[]>(`/api/history${filter === "all" ? "" : `?kind=${filter}`}`),
    retry: false,
  })
}
