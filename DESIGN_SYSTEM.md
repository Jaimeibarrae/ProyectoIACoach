# Sistema visual — "Asphalt + Rosa"

**Concepto:** instrumento de precisión, no panel administrativo. Superficies de asfalto azul-negro, un único acento rosa (maglia rosa) y una rampa fría→cálida reservada **solo** para zonas de potencia: el color siempre significa algo.
Decisión: el generador de ui-ux-pro-max propuso slate + verde genérico; se descartó por ser el valor por defecto de cualquier dashboard.

| Token | Oscuro | Uso |
|---|---|---|
| background | oklch(0.16 0.01 255) | fondo |
| card | oklch(0.20 0.012 255) | superficies |
| primary | oklch(0.70 0.20 5) | acción, activo, foco |
| muted-foreground | oklch(0.72 0.016 250) | texto secundario |
| zone-1…7 | gris-azul → cian → verde → amarillo → naranja → rojo → rosa | solo datos de zonas |
| ok / warn / destructive | verde / ámbar / rojo | estado de servicios y alertas |

Tipografía: **Instrument Sans** (interfaz) y **JetBrains Mono** (cifras tabulares). Radio 0.5 rem. Movimiento mínimo; respeta `prefers-reduced-motion`.

Principios: (1) toda métrica lleva unidad y periodo; (2) sin dato → «—» + qué lo alimentará, nunca un número inventado; (3) elemento memorable: la escalera de zonas; (4) componentes shadcn con tokens semánticos, sin colores crudos; (5) sidebar agrupada con insignia de fase para secciones aún no habilitadas.

Pendiente: verificar contraste numéricamente (AA) de muted-foreground y zonas en ambos temas.
