import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { api } from "@/lib/api"

export interface ActivitySummary {
  id: string
  name: string
  sport: string
  startTimeUtc: string
  durationSeconds: number
  distanceMeters: number | null
  elevationGainMeters: number | null
  avgPowerWatts: number | null
  maxPowerWatts: number | null
  avgHeartRate: number | null
  maxHeartRate: number | null
  sourceFormat: string
  sourceFileName: string
}

export interface ImportResult { fileName: string; status: "imported" | "duplicate" | "error"; message: string | null; activityId: string | null }
export interface ImportResponse { imported: number; duplicates: number; failed: number; results: ImportResult[] }

export function useActivities() {
  return useQuery({ queryKey: ["activities"], queryFn: () => api<{ total: number; items: ActivitySummary[] }>("/api/activities?take=100"), retry: false })
}

function invalidate(qc: ReturnType<typeof useQueryClient>) {
  qc.invalidateQueries({ queryKey: ["activities"] })
  qc.invalidateQueries({ queryKey: ["system-status"] })
  qc.invalidateQueries({ queryKey: ["history"] })
}

export function useImportActivities() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (files: File[]) => {
      const form = new FormData()
      files.forEach((f) => form.append("files", f))
      return api<ImportResponse>("/api/activities/import", { method: "POST", form, signal: AbortSignal.timeout(180_000) })
    },
    onSuccess: () => invalidate(qc),
  })
}

export function useDeleteActivity() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => api<void>(`/api/activities/${id}`, { method: "DELETE" }),
    onSuccess: () => invalidate(qc),
  })
}

export interface Sample { elapsedSeconds: number; powerWatts: number | null; heartRate: number | null; cadence: number | null; speedMps: number | null; altitudeMeters: number | null }
export interface ActivityDetail extends ActivitySummary { avgCadence: number | null; importedAt: string }
export interface ActivityAnalysis { normalizedPowerWatts: number | null; intensityFactor: number | null; tss: number | null; ftpUsed: number | null; hrTssEstimated: number | null; thresholdHrUsed: number | null }

export function useActivity(id: string | undefined) {
  return useQuery({
    queryKey: ["activity", id],
    enabled: !!id,
    queryFn: () => api<{ activity: ActivityDetail; analysis: ActivityAnalysis; samples: Sample[] }>(`/api/activities/${id}`),
    retry: false,
  })
}

/** Reduce a ~maxPoints promediando por tramos (los null se ignoran; un tramo sin datos queda null). */
export function downsample(samples: Sample[], maxPoints = 600): Sample[] {
  if (samples.length <= maxPoints) return samples
  const size = Math.ceil(samples.length / maxPoints)
  const avg = (xs: (number | null)[]) => { const v = xs.filter((x): x is number => x !== null); return v.length ? v.reduce((a, b) => a + b, 0) / v.length : null }
  const out: Sample[] = []
  for (let i = 0; i < samples.length; i += size) {
    const c = samples.slice(i, i + size)
    out.push({
      elapsedSeconds: c[0].elapsedSeconds,
      powerWatts: avg(c.map((s) => s.powerWatts)), heartRate: avg(c.map((s) => s.heartRate)), cadence: avg(c.map((s) => s.cadence)),
      speedMps: avg(c.map((s) => s.speedMps)), altitudeMeters: avg(c.map((s) => s.altitudeMeters)),
    })
  }
  return out
}
