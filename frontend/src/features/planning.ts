import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { api } from "@/lib/api"
import { tzOffset } from "@/lib/time"

export type WorkoutType = "Rest" | "Recovery" | "Endurance" | "Tempo" | "SweetSpot" | "Threshold" | "Vo2Max" | "Race"
export type PlanGoal = "Base" | "Ftp" | "Event"
export type WorkoutStatus = "planned" | "done" | "missed" | "skipped" | "rest"
export type Weekday = "Monday" | "Tuesday" | "Wednesday" | "Thursday" | "Friday" | "Saturday" | "Sunday"

export interface WorkoutStep { label: string; durationSeconds: number; pctFtpLow: number; pctFtpHigh: number }
export interface Template { id: string; name: string; type: WorkoutType; defaultMinutes: number; description: string }
export interface Workout {
  id: string; planId: string | null; date: string; name: string; description: string | null; type: WorkoutType
  steps: WorkoutStep[]; durationSeconds: number; estimatedTss: number; skipped: boolean; status: WorkoutStatus; completedActivityIds: string[]
}
export interface Plan { id: string; name: string; goal: PlanGoal; startDate: string; weeks: number; hoursPerWeek: number; eventDate: string | null; days: Weekday[]; workouts: number }
export interface Preview { steps: WorkoutStep[]; durationSeconds: number; estimatedTss: number }
export interface NewWorkout { date: string; templateId?: string; type?: WorkoutType; name?: string; durationMinutes?: number }
export interface NewPlan { name: string; goal: PlanGoal; startDate: string; weeks: number; hoursPerWeek: number; days: Weekday[]; eventDate: string | null }

export const TYPE_LABEL: Record<WorkoutType, string> = {
  Rest: "Descanso", Recovery: "Recuperación", Endurance: "Resistencia", Tempo: "Tempo", SweetSpot: "Sweet spot", Threshold: "Umbral", Vo2Max: "VO2max", Race: "Evento",
}
export const STATUS_LABEL: Record<WorkoutStatus, string> = { planned: "Planificada", done: "Hecha", missed: "No realizada", skipped: "Omitida", rest: "Descanso" }

export const useTemplates = () => useQuery({ queryKey: ["templates"], queryFn: () => api<Template[]>("/api/planning/templates"), staleTime: Infinity })
export const useWorkouts = (from: string, to: string) =>
  useQuery({ queryKey: ["workouts", from, to], queryFn: () => api<Workout[]>(`/api/planning/workouts?from=${from}&to=${to}&tzOffsetMinutes=${tzOffset()}`), retry: false })
export const usePlans = () => useQuery({ queryKey: ["plans"], queryFn: () => api<Plan[]>("/api/planning/plans"), retry: false })
export const usePreview = (type: WorkoutType, minutes: number) =>
  useQuery({ queryKey: ["preview", type, minutes], queryFn: () => api<Preview>(`/api/planning/preview?type=${type}&minutes=${minutes}`), retry: false, placeholderData: (p) => p })

function useInvalidate() {
  const qc = useQueryClient()
  return () => { qc.invalidateQueries({ queryKey: ["workouts"] }); qc.invalidateQueries({ queryKey: ["plans"] }); qc.invalidateQueries({ queryKey: ["assessment"] }) }
}
export function useAddWorkout() { const inv = useInvalidate(); return useMutation({ mutationFn: (w: NewWorkout) => api<Workout>("/api/planning/workouts", { method: "POST", json: w }), onSuccess: inv }) }
export function useUpdateWorkout() {
  const inv = useInvalidate()
  return useMutation({ mutationFn: ({ id, ...b }: { id: string; date: string; skipped?: boolean; name?: string }) => api<void>(`/api/planning/workouts/${id}`, { method: "PUT", json: b }), onSuccess: inv })
}
export function useDeleteWorkout() { const inv = useInvalidate(); return useMutation({ mutationFn: (id: string) => api<void>(`/api/planning/workouts/${id}`, { method: "DELETE" }), onSuccess: inv }) }
export function useCreatePlan() { const inv = useInvalidate(); return useMutation({ mutationFn: (p: NewPlan) => api<{ id: string; workouts: number }>("/api/planning/plans", { method: "POST", json: p }), onSuccess: inv }) }
export function useDeletePlan() { const inv = useInvalidate(); return useMutation({ mutationFn: (id: string) => api<void>(`/api/planning/plans/${id}`, { method: "DELETE" }), onSuccess: inv }) }
