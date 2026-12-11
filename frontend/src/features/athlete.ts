import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { api, ApiError } from "@/lib/api"

export type MetricType = "FtpWatts" | "WeightKg" | "MaxHeartRate" | "ThresholdHeartRate" | "MaxPowerWatts"
export type MetricMethod = "manual" | "test20" | "ramp" | "estimated" | "imported"

export interface Metric {
  id: string
  type: MetricType
  value: number
  effectiveDate: string
  method: MetricMethod
  isProvisional: boolean
  notes: string | null
}

export interface Athlete {
  id: string
  name: string
  birthDate: string | null
  heightCm: number | null
  sex: string | null
  discipline: string
  experienceLevel: string
  isDemo: boolean
  currentMetrics: Metric[]
}

export interface ProfileInput {
  name: string
  birthDate: string | null
  heightCm: number | null
  sex: string | null
  discipline: string
  experienceLevel: string
}

export interface MetricInput {
  type: MetricType
  value: number
  effectiveDate: string
  method: MetricMethod
  isProvisional: boolean
  notes: string | null
}

/** null = aún no existe perfil (404 esperado, no es un error). */
export function useAthlete() {
  return useQuery({
    queryKey: ["athlete"],
    queryFn: async () => {
      try { return await api<Athlete>("/api/athlete") }
      catch (e) { if (e instanceof ApiError && e.status === 404) return null; throw e }
    },
    retry: false,
  })
}

export function useMetricHistory(type: MetricType) {
  return useQuery({ queryKey: ["metrics", type], queryFn: () => api<Metric[]>(`/api/athlete/metrics?type=${type}`), retry: false })
}

export function useSaveProfile() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (p: ProfileInput) => api<void>("/api/athlete", { method: "PUT", json: p }),
    onSuccess: () => qc.invalidateQueries({ queryKey: ["athlete"] }),
  })
}

export function useAddMetric() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (m: MetricInput) => api<Metric>("/api/athlete/metrics", { method: "POST", json: m }),
    onSuccess: () => {
      qc.invalidateQueries({ queryKey: ["athlete"] })
      qc.invalidateQueries({ queryKey: ["metrics"] })
      qc.invalidateQueries({ queryKey: ["history"] })
    },
  })
}
