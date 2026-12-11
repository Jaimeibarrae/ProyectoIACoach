import { useMutation, useQuery, useQueryClient } from "@tanstack/react-query"
import { api } from "@/lib/api"
import { tzOffset } from "@/lib/time"

export interface CoachMessage { id: string; role: "user" | "assistant"; content: string; model: string | null; createdAt: string }
export interface CoachSettings { model: string | null; temperature: number; ollamaAvailable: boolean; ollamaError: string | null; installedModels: string[] }

export const useCoachMessages = () => useQuery({ queryKey: ["coach-messages"], queryFn: () => api<CoachMessage[]>("/api/coach/messages"), retry: false })
export const useCoachSettings = () => useQuery({ queryKey: ["coach-settings"], queryFn: () => api<CoachSettings>("/api/coach/settings"), retry: false })
export const useCoachContext = (enabled: boolean) => useQuery({ queryKey: ["coach-context"], enabled, queryFn: () => api<{ context: string }>(`/api/coach/context?tzOffsetMinutes=${tzOffset()}`), retry: false })

export function useChat() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (message: string) => api<{ reply: CoachMessage }>("/api/coach/chat", { method: "POST", json: { message, tzOffsetMinutes: tzOffset() }, signal: AbortSignal.timeout(200_000) }),
    onSettled: () => qc.invalidateQueries({ queryKey: ["coach-messages"] }),
  })
}
export function useClearChat() {
  const qc = useQueryClient()
  return useMutation({ mutationFn: () => api<void>("/api/coach/messages", { method: "DELETE" }), onSuccess: () => qc.invalidateQueries({ queryKey: ["coach-messages"] }) })
}
export function useSaveCoachSettings() {
  const qc = useQueryClient()
  return useMutation({
    mutationFn: (s: { model?: string; temperature?: number }) => api<void>("/api/coach/settings", { method: "PUT", json: s }),
    onSuccess: () => { qc.invalidateQueries({ queryKey: ["coach-settings"] }); qc.invalidateQueries({ queryKey: ["system-status"] }) },
  })
}
