import { afterEach, describe, expect, it, vi } from "vitest"
import { ApiError, api } from "@/lib/api"
import { addDays, localISO, mondayOf } from "@/lib/time"
import { COGGAN_ZONES, zoneWatts } from "@/lib/power-zones"
import { downsample, type Sample } from "@/features/activities"

afterEach(() => vi.restoreAllMocks())

const res = (status: number, body?: unknown) => new Response(body === undefined ? null : JSON.stringify(body), { status, headers: { "Content-Type": "application/json" } })

describe("api()", () => {
  it("devuelve el JSON de una respuesta correcta", async () => {
    vi.spyOn(globalThis, "fetch").mockResolvedValue(res(200, { ok: 1 }))
    expect(await api("/x")).toEqual({ ok: 1 })
  })
  it("acepta 204 sin cuerpo", async () => {
    vi.spyOn(globalThis, "fetch").mockResolvedValue(new Response(null, { status: 204 }))
    expect(await api("/x", { method: "DELETE" })).toBeUndefined()
  })
  it("envía JSON con Content-Type", async () => {
    const f = vi.spyOn(globalThis, "fetch").mockResolvedValue(res(200, {}))
    await api("/x", { method: "PUT", json: { a: 1 } })
    const init = f.mock.calls[0][1]!
    expect(init.body).toBe('{"a":1}')
    expect((init.headers as Record<string, string>)["Content-Type"]).toBe("application/json")
  })
  it("convierte errores de validación en campos con minúscula inicial", async () => {
    vi.spyOn(globalThis, "fetch").mockResolvedValue(res(400, { title: "Validación", errors: { Name: ["Obligatorio"], heightCm: ["Rango"] } }))
    const e = (await api("/x").catch((x: unknown) => x)) as ApiError
    expect(e).toBeInstanceOf(ApiError)
    expect(e.status).toBe(400)
    expect(e.fields).toEqual({ name: ["Obligatorio"], heightCm: ["Rango"] })
  })
  it("usa el detalle del problema como mensaje", async () => {
    vi.spyOn(globalThis, "fetch").mockResolvedValue(res(503, { title: "x", detail: "Ollama no disponible" }))
    await expect(api("/x")).rejects.toThrow("Ollama no disponible")
  })
  it("traduce un fallo de red a un mensaje comprensible", async () => {
    vi.spyOn(globalThis, "fetch").mockRejectedValue(new TypeError("Failed to fetch"))
    await expect(api("/x")).rejects.toThrow("No se pudo contactar con el backend.")
  })
})

describe("fechas locales", () => {
  it("localISO usa el día local, no el UTC", () => expect(localISO(new Date(2026, 0, 5, 23, 59))).toBe("2026-01-05"))
  it("addDays cruza meses y años", () => { expect(addDays("2026-12-31", 1)).toBe("2027-01-01"); expect(addDays("2026-03-01", -1)).toBe("2026-02-28") })
  it("mondayOf devuelve el lunes de la semana", () => { expect(mondayOf("2026-01-07")).toBe("2026-01-05"); expect(mondayOf("2026-01-11")).toBe("2026-01-05"); expect(mondayOf("2026-01-05")).toBe("2026-01-05") })
})

describe("zonas de potencia (Coggan)", () => {
  it("cubre 7 zonas contiguas", () => {
    expect(COGGAN_ZONES).toHaveLength(7)
    COGGAN_ZONES.slice(1).forEach((z, i) => expect(z.minPct).toBe((COGGAN_ZONES[i].maxPct ?? 0) + 1))
  })
  it("calcula vatios a partir del FTP", () => {
    expect(zoneWatts(COGGAN_ZONES[3], 200)).toEqual({ min: 182, max: 210 })
    expect(zoneWatts(COGGAN_ZONES[6], 200).max).toBeNull()
  })
})

describe("downsample", () => {
  const mk = (n: number): Sample[] => Array.from({ length: n }, (_, i) => ({ elapsedSeconds: i, powerWatts: i % 2 ? 200 : 100, heartRate: null, cadence: null, speedMps: null, altitudeMeters: null }))
  it("no toca series cortas", () => { const s = mk(100); expect(downsample(s, 600)).toBe(s) })
  it("reduce y promedia por tramos", () => {
    const out = downsample(mk(1200), 600)
    expect(out).toHaveLength(600)
    expect(out[0].powerWatts).toBe(150)
  })
  it("deja null los canales sin datos", () => expect(downsample(mk(1200), 600)[0].heartRate).toBeNull())
})
