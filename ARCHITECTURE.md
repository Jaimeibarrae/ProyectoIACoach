# Arquitectura

Monolito modular. `backend/` (ASP.NET Core 8): **Domain** (entidades, cálculos puros) → **Infrastructure** (EF Core/Npgsql, Ollama) → **Api** (controladores, middleware). `frontend/`: SPA React + Vite con `HashRouter` (compatible con GitHub Pages).

Principios: cálculos deportivos deterministas en C# (servicios puros con pruebas); la IA solo interpreta resultados ya calculados; la app funciona sin Ollama; datos históricos inmutables (`AthleteMetric` añade filas, no sobrescribe); sin secretos en frontend ni Git (`ConnectionStrings__Default` / `.env`).

Convenciones de carga (Fase 3): día = fecha local del atleta; días sin entrenar cuentan TSS = 0; CTL/ATL inician en 0 (o semilla explícita) en la primera fecha con datos; TSB = CTL(ayer) − ATL(hoy). TSS de potencia, FC y RPE no se mezclan.

## GitHub Pages — validación
Fuentes: [límites de Pages](https://docs.github.com/en/pages/getting-started-with-github-pages/github-pages-limits), [Tailscale Serve](https://tailscale.com/docs/features/tailscale-serve).
- Solo contenido estático. Gratis en **repos públicos** (privados requieren plan de pago; que el sitio publicado siga siendo público con plan Pro/Team viene de una fuente de terceros: *verificar*). Límites: sitio 1 GB, 100 GB/mes (blando), despliegue máx. 10 min.
- Consecuencia: repo y frontend públicos → nada sensible en ellos. Tus datos viven solo en tu backend.
- Pages sirve HTTPS ⇒ el navegador bloquea llamadas a un backend `http://` remoto (contenido mixto): el backend necesita HTTPS válido. Tailscale Serve da certificado `*.ts.net` accesible solo dentro de tu tailnet (Funnel sí es público: **no usarlo**).
- **No verificado:** comportamiento actual de los navegadores al llamar desde un sitio HTTPS público a `localhost`/red privada (permiso de acceso a red local). Probar en Fase 8.

## Comparativa
| | A. Híbrida (Pages + backend/BD/Ollama en tu PC + Tailscale) | B. Todo remoto | C. Todo local |
|---|---|---|---|
| Coste | 0 € (Pages público + Tailscale personal) | Hosting/BD gestionados suelen tener cuota o pago; Ollama seguiría necesitando tu PC | 0 € |
| Complejidad | Media | Alta (secretos, backups, auth fuerte) | Baja |
| Seguridad | Buena: nada expuesto a Internet | Superficie pública → auth obligatoria | Muy buena (solo localhost) |
| Disponibilidad | Requiere PC encendido; la UI abre siempre y avisa | Backend 24/7; Ollama local | Solo con el PC |
| Móvil / remoto | Sí, con la app Tailscale | Sí | No |
| Persistencia | Tu PC (backups propios) | Proveedor | Tu PC |
| Ollama | Local, nunca expuesto | Local/privado → complejo | Local |

**Recomendación:** empezar con **C** (funciona ya) y activar **A** en la Fase 8 si quieres acceso móvil: mismo código, solo cambian `VITE_API_URL` y CORS. B se descarta por costes recurrentes y mayor superficie de ataque.
