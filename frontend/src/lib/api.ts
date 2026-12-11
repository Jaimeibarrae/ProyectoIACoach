export const API_URL = (import.meta.env.VITE_API_URL as string | undefined) ?? "http://localhost:5162"

export class ApiError extends Error {
  status?: number
  /** Errores de validación por campo (ProblemDetails de ASP.NET), en minúscula inicial. */
  fields?: Record<string, string[]>
  constructor(message: string, status?: number, fields?: Record<string, string[]>) {
    super(message)
    this.status = status
    this.fields = fields
  }
}

type Init = Omit<RequestInit, "body"> & { json?: unknown; form?: FormData }

export async function api<T>(path: string, init: Init = {}): Promise<T> {
  const { json, form, ...rest } = init
  const headers = json !== undefined ? { "Content-Type": "application/json", ...rest.headers } : rest.headers
  let res: Response
  try {
    res = await fetch(`${API_URL}${path}`, {
      ...rest,
      headers,
      body: form ?? (json !== undefined ? JSON.stringify(json) : undefined),
      signal: rest.signal ?? AbortSignal.timeout(8000),
    })
  } catch {
    throw new ApiError("No se pudo contactar con el backend.")
  }
  if (!res.ok) {
    const p = await res.json().catch(() => null) as { title?: string; detail?: string; errors?: Record<string, string[]> } | null
    const fields = p?.errors && Object.fromEntries(Object.entries(p.errors).map(([k, v]) => [k.charAt(0).toLowerCase() + k.slice(1), v]))
    throw new ApiError(p?.detail ?? p?.title ?? `El backend respondió ${res.status}.`, res.status, fields)
  }
  if (res.status === 204) return undefined as T
  const text = await res.text()
  return (text ? JSON.parse(text) : undefined) as T
}
