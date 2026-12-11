import { render, screen } from "@testing-library/react"
import { describe, expect, it } from "vitest"
import { MarkdownLite } from "@/components/markdown-lite"

describe("MarkdownLite", () => {
  it("renderiza negrita y listas", () => {
    const { container } = render(<MarkdownLite text={"Hola **fuerte**\n- uno\n- dos\n\n1. a\n2. b"} />)
    expect(screen.getByText("fuerte").tagName).toBe("STRONG")
    expect(container.querySelectorAll("ul li")).toHaveLength(2)
    expect(container.querySelectorAll("ol li")).toHaveLength(2)
  })
  it("no interpreta HTML del modelo", () => {
    const { container } = render(<MarkdownLite text={'<img src=x onerror="alert(1)"> <script>alert(1)</script>'} />)
    expect(container.querySelector("img")).toBeNull()
    expect(container.querySelector("script")).toBeNull()
    expect(container.textContent).toContain("<script>")
  })
  it("renderiza encabezados como texto destacado", () => {
    render(<MarkdownLite text="## Recomendación" />)
    expect(screen.getByText("Recomendación")).toHaveClass("font-semibold")
  })
})
