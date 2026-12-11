import { Fragment, type ReactNode } from "react"

/** Inline: **negrita** y *cursiva*. Construye elementos React (nunca HTML en bruto), así que el texto del modelo no puede inyectar marcado. */
function inline(text: string): ReactNode[] {
  return text.split(/(\*\*[^*]+\*\*|\*[^*\s][^*]*\*)/g).filter(Boolean).map((part, i) =>
    part.startsWith("**") && part.endsWith("**") && part.length > 4 ? <strong key={i}>{part.slice(2, -2)}</strong>
    : part.startsWith("*") && part.endsWith("*") && part.length > 2 ? <em key={i}>{part.slice(1, -1)}</em>
    : <Fragment key={i}>{part}</Fragment>)
}

/** Subconjunto de Markdown que usan las respuestas del coach: párrafos, listas con "-", "*" o "1.", y encabezados. */
export function MarkdownLite({ text }: { text: string }) {
  const blocks: ReactNode[] = []
  let list: { ordered: boolean; items: string[] } | null = null
  const flush = () => {
    if (!list) return
    const Tag = list.ordered ? "ol" : "ul"
    blocks.push(<Tag key={blocks.length} className={`my-1 ml-5 flex flex-col gap-0.5 ${list.ordered ? "list-decimal" : "list-disc"}`}>{list.items.map((it, i) => <li key={i}>{inline(it)}</li>)}</Tag>)
    list = null
  }
  for (const raw of text.split("\n")) {
    const line = raw.trimEnd()
    const bullet = /^\s*[-*•]\s+(.*)$/.exec(line); const num = /^\s*\d+[.)]\s+(.*)$/.exec(line); const head = /^#{1,4}\s+(.*)$/.exec(line)
    if (bullet || num) {
      const ordered = !!num
      if (list && list.ordered !== ordered) flush()
      list ??= { ordered, items: [] }
      list.items.push((bullet ?? num)![1])
    } else {
      flush()
      if (head) blocks.push(<p key={blocks.length} className="mt-2 font-semibold">{inline(head[1])}</p>)
      else if (line.trim()) blocks.push(<p key={blocks.length} className="my-1">{inline(line)}</p>)
    }
  }
  flush()
  return <div className="text-sm">{blocks}</div>
}
