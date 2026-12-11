import { useEffect, useRef, useState } from "react"
import { Link } from "react-router-dom"
import { Bot, CircleAlert, Send, Trash2 } from "lucide-react"
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from "@/components/ui/card"
import { Button } from "@/components/ui/button"
import { Input } from "@/components/ui/input"
import { Alert, AlertDescription, AlertTitle } from "@/components/ui/alert"
import { useChat, useClearChat, useCoachContext, useCoachMessages, useCoachSettings, useSaveCoachSettings } from "@/features/coach"
import { MarkdownLite } from "@/components/markdown-lite"
import { cn } from "@/lib/utils"

const SUGGESTIONS = ["¿Cómo está mi forma ahora mismo?", "¿Qué debería hacer hoy?", "Resume mi última semana de entrenamiento", "¿Qué datos me faltan por registrar?"]

function Settings() {
  const { data: s } = useCoachSettings()
  const save = useSaveCoachSettings()
  const [showCtx, setShowCtx] = useState(false)
  const { data: ctx, isFetching } = useCoachContext(showCtx)
  const models = s?.installedModels ?? []
  return (
    <Card>
      <CardHeader><CardTitle>Ajustes del coach</CardTitle><CardDescription>El modelo corre en tu equipo con Ollama; tus datos no salen de él.</CardDescription></CardHeader>
      <CardContent className="flex flex-col gap-4">
        {s && !s.ollamaAvailable && <Alert variant="destructive"><CircleAlert /><AlertTitle>Ollama no está disponible</AlertTitle><AlertDescription>{s.ollamaError ?? "Inícialo con `ollama serve`."} El resto de la aplicación sigue funcionando.</AlertDescription></Alert>}
        <div className="grid gap-4 sm:grid-cols-2">
          <label className="flex flex-col gap-1.5 text-sm font-medium">Modelo
            <select className="h-9 w-full rounded-md border bg-transparent px-3 text-sm" value={s?.model ?? ""} disabled={models.length === 0 || save.isPending} onChange={(e) => save.mutate({ model: e.target.value })}>
              {!s?.model && <option value="">Elige un modelo…</option>}
              {s?.model && !models.includes(s.model) && <option value={s.model}>{s.model} (no instalado)</option>}
              {models.map((m) => <option key={m} value={m}>{m}</option>)}
            </select></label>
          <label className="flex flex-col gap-1.5 text-sm font-medium">Creatividad: {(s?.temperature ?? 0.3).toFixed(1)}
            <input type="range" min={0} max={1} step={0.1} defaultValue={s?.temperature ?? 0.3} key={s?.temperature} onChange={(e) => save.mutate({ temperature: Number(e.target.value) })} aria-label="Temperatura del modelo" />
            <span className="text-xs font-normal text-muted-foreground">Más baja = respuestas más estables y apegadas a los datos.</span></label>
        </div>
        <div>
          <Button variant="outline" size="sm" onClick={() => setShowCtx((v) => !v)}>{showCtx ? "Ocultar" : "Ver"} los datos que se envían al modelo</Button>
          {showCtx && <pre className="mt-2 max-h-72 overflow-auto rounded-lg border bg-muted/40 p-3 text-xs whitespace-pre-wrap">{isFetching ? "Cargando…" : ctx?.context}</pre>}
        </div>
      </CardContent>
    </Card>
  )
}

export default function CoachPage() {
  const { data: messages } = useCoachMessages()
  const { data: s } = useCoachSettings()
  const chat = useChat(); const clear = useClearChat()
  const [text, setText] = useState("")
  const [pending, setPending] = useState<string | null>(null)
  const end = useRef<HTMLDivElement>(null)
  useEffect(() => { end.current?.scrollIntoView({ block: "end" }) }, [messages?.length, pending])

  const send = (m: string) => {
    const msg = m.trim(); if (!msg || chat.isPending) return
    setPending(msg); setText("")
    chat.mutate(msg, { onSettled: () => setPending(null) })
  }
  const blocked = !!s && (!s.ollamaAvailable || !s.model)

  return (
    <div className="mx-auto flex w-full max-w-3xl flex-col gap-6">
      <Card>
        <CardHeader className="flex-row items-start justify-between gap-2">
          <div><CardTitle className="flex items-center gap-2"><Bot className="size-5" /> Conversación</CardTitle>
            <CardDescription>Explica tus números ya calculados. No es un médico ni inventa métricas: si falta un dato, te lo dirá.</CardDescription></div>
          {(messages?.length ?? 0) > 0 && <Button variant="ghost" size="sm" disabled={clear.isPending} onClick={() => { if (confirm("¿Borrar toda la conversación?")) clear.mutate() }}><Trash2 /> Borrar</Button>}
        </CardHeader>
        <CardContent className="flex flex-col gap-4">
          <div className="flex max-h-[28rem] min-h-40 flex-col gap-3 overflow-y-auto pr-1" aria-live="polite">
            {(messages?.length ?? 0) === 0 && !pending && (
              <div className="flex flex-col gap-2 py-4 text-sm text-muted-foreground"><p>Pregúntame sobre tu forma, tu semana o tu próxima sesión. Por ejemplo:</p>
                <div className="flex flex-wrap gap-2">{SUGGESTIONS.map((q) => <Button key={q} variant="outline" size="sm" disabled={blocked || chat.isPending} onClick={() => send(q)}>{q}</Button>)}</div></div>
            )}
            {messages?.map((m) => (
              <div key={m.id} className={cn("max-w-[85%] rounded-lg px-3 py-2 text-sm", m.role === "user" ? "self-end bg-primary text-primary-foreground whitespace-pre-wrap" : "self-start border bg-card")}>
                {m.role === "assistant" ? <MarkdownLite text={m.content} /> : m.content}{m.role === "assistant" && m.model && <div className="mt-1 text-[10px] text-muted-foreground">{m.model}</div>}
              </div>
            ))}
            {pending && <div className="max-w-[85%] self-end rounded-lg bg-primary/70 px-3 py-2 text-sm whitespace-pre-wrap text-primary-foreground">{pending}</div>}
            {chat.isPending && <div className="self-start text-sm text-muted-foreground">El coach está pensando… un modelo local puede tardar hasta un par de minutos.</div>}
            <div ref={end} />
          </div>
          {chat.error && <Alert variant="destructive"><CircleAlert /><AlertTitle>El coach no pudo responder</AlertTitle><AlertDescription>{(chat.error as Error).message}</AlertDescription></Alert>}
          {blocked && <p className="text-sm text-muted-foreground">{!s?.ollamaAvailable ? "Ollama no está disponible." : <>Elige un modelo en los ajustes de abajo.</>} <Link className="underline" to="/configuracion">Ver estado de servicios</Link></p>}
          <form className="flex gap-2" onSubmit={(e) => { e.preventDefault(); send(text) }}>
            <Input value={text} maxLength={2000} placeholder="Escribe tu pregunta…" disabled={blocked || chat.isPending} onChange={(e) => setText(e.target.value)} aria-label="Mensaje para el coach" />
            <Button type="submit" disabled={blocked || chat.isPending || !text.trim()}><Send /> Enviar</Button>
          </form>
        </CardContent>
      </Card>
      <Settings />
    </div>
  )
}
