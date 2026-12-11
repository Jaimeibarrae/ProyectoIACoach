import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { api } from "@/lib/api"
import { tzOffset } from "@/lib/time"

export interface WellnessEntry { date: string; sleepHours: number | null; sleepQuality: number | null; fatigue: number | null; stress: number | null; soreness: number | null; restingHr: number | null; notes: string | null }
export type WellnessInput = Omit<WellnessEntry, "date">
export type ReadinessLevel = "Unknown" | "Green" | "Amber" | "Red"
export interface Assessment { level: ReadinessLevel; flags: string[]; suggestion: string; hasRecentWellness: boolean; disclaimer: string }

export const useEntries = (from: string, to: string) => useQuery({ queryKey: ["wellness", from, to], queryFn: () => api<WellnessEntry[]>(`/api/recovery/entries?from=${from}&to=${to}`), retry: false })
export const useAssessment = () => useQuery({ queryKey: ["assessment"], queryFn: () => api<Assessment>(`/api/recovery/assessment?tzOffsetMinutes=${tzOffset()}`), retry: false })

export function useSaveEntry() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: ({ date, ...b }: WellnessInput & { date: string }) => api<void>(`/api/recovery/entries/${date}`, { method: "PUT", json: b }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ["wellness"] }); qc.invalidateQueries({ queryKey: ["assessment"] }) },
  })
}
export function useAdapt() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: () => api<{ changed: boolean; message: string }>(`/api/recovery/adapt?tzOffsetMinutes=${tzOffset()}`, { method: "POST" }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ["workouts"] }); qc.invalidateQueries({ queryKey: ["assessment"] }) },
  })
}
