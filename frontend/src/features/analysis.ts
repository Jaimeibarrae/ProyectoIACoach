import { useQuery } from "@tanstack/react-query"
import { api } from "@/lib/api"

export interface LoadPoint { date: string; tss: number; ctl: number; atl: number; tsb: number }
export interface LoadResponse {
  hasData: boolean
  series: LoadPoint[]
  current: { date: string; ctl: number; atl: number; tsb: number } | null
  week: { from: string; activities: number; tss: number; durationSeconds: number; distanceMeters: number | null; elevationGainMeters: number | null } | null
  activitiesWithoutTss: number
}
export interface CurvePoint { seconds: number; watts: number; activityId: string; activityName: string; date: string; startSecond: number }
export interface FtpSuggestion { watts: number; basis: string; best20MinWatts: number; activityId: string; date: string }
export interface CurveResponse { days: number; activitiesAnalyzed: number; ftpSuggestion: FtpSuggestion | null; points: CurvePoint[] }

import { tzOffset as tz } from "@/lib/time"

export function useLoad(days = 90) {
  return useQuery({ queryKey: ["analysis-load", days], queryFn: () => api<LoadResponse>(`/api/analysis/load?days=${days}&tzOffsetMinutes=${tz()}`), retry: false })
}
export function usePowerCurve(days = 90) {
  return useQuery({ queryKey: ["analysis-curve", days], queryFn: () => api<CurveResponse>(`/api/analysis/power-curve?days=${days}`), retry: false, staleTime: 60_000 })
}
