# Cycling Coach AI

Entrenador personal de ciclismo de ruta: importa tus salidas, calcula tu carga de entrenamiento, planifica y te acompaña con un coach de IA **local** (Ollama). Monolito modular: React + ASP.NET Core + PostgreSQL. Tus datos se quedan en tu equipo.

## Qué hace
| Sección | Contenido |
|---|---|
| **Perfil** | Datos personales y métricas (FTP, peso, FC) con historial inmutable: cada valor se añade con fecha y método. |
| **Actividades** | Importa `.fit`, `.tcx` y `.csv` (varios a la vez, sin duplicados). Detalle con gráficas de potencia, FC y altitud. |
| **Rendimiento / Perfil de potencia** | NP, IF, TSS, CTL/ATL/TSB y curva de mejores esfuerzos (5 s – 60 min). Sugerencia de FTP orientativa. |
| **Calendario / Entrenamientos / Plan** | Sesiones estructuradas (% FTP), plantillas y planes de 4–16 semanas generados con reglas deterministas. |
| **Recuperación** | Registro diario de sueño, fatiga y estrés; valoración con reglas transparentes y adaptación de la próxima sesión. |
| **AI Coach** | Chat con un modelo local que **interpreta números ya calculados**; puedes ver exactamente qué datos se le envían. |
| **Exportar** | CSV, calendario `.ics` y copia completa en JSON. |

Principios: los cálculos deportivos son deterministas y están probados en C#; la IA nunca calcula ni inventa métricas; la app funciona sin Ollama; sin datos no hay cifras (estados vacíos honestos).

## Requisitos
.NET 8 SDK · Node 22+ · Docker Desktop · Ollama (opcional)

## Arranque rápido (Docker, todo en uno)
```powershell
copy .env.example .env               # y cambia POSTGRES_PASSWORD
docker compose --profile app up -d --build
```
Abre **http://localhost:8081** (interfaz) · API en http://localhost:5162. Las migraciones se aplican solas al arrancar. Ollama debe estar en tu PC (`ollama serve`); el contenedor lo alcanza por `host.docker.internal`.

## Desarrollo
```powershell
docker compose up -d                 # solo PostgreSQL en 127.0.0.1:5432
$env:ConnectionStrings__Default = "Host=localhost;Port=5432;Database=cyclingcoach;Username=cyclingcoach;Password=<tu clave>"
dotnet run --project backend/src/CyclingCoach.Api      # http://localhost:5162 (Swagger en /swagger)
cd frontend; npm install; npm run dev                  # http://localhost:5173
```
Pruebas: `dotnet test backend/CyclingCoach.sln` · `npm run lint; npm test; npm run build` (en `frontend/`).

**Entorno de pruebas aislado:** `.\scripts\qa.ps1 up` crea la base `cyclingcoach_qa` y levanta API (5163) y UI (5174) sin tocar tus datos; `.\scripts\qa.ps1 down` lo elimina. Usa siempre esto, nunca tu base real, para probar con datos de ejemplo.

## Copias de seguridad
```powershell
.\scripts\backup.ps1                                   # genera backups\cyclingcoach-AAAAMMDD-HHMM.sql (conserva 14)
.\scripts\restore.ps1 -File backups\<archivo>.sql -Database cyclingcoach_qa   # probar una copia sin riesgo
.\scripts\restore.ps1 -File backups\<archivo>.sql      # restaurar la base real (pide confirmación; detén antes el backend)
```
Para automatizarlo en Windows: Programador de tareas → ejecutar `powershell -File <ruta>\scripts\backup.ps1` a diario. La pantalla *Configuración y estado* muestra la fecha de la última copia. Las copias contienen tus datos personales: están en `.gitignore`, no las subas a ningún sitio público.

## Acceso desde el móvil o la web (opcional)
El frontend es estático y se puede publicar en **GitHub Pages** (`.github/workflows/pages.yml`, repositorio público); el backend, la base de datos y Ollama siguen en tu PC.
1. Instala [Tailscale](https://tailscale.com) en el PC y el móvil, y en el PC: `tailscale serve --bg 5162` (da una URL `https://<pc>.<tailnet>.ts.net` con HTTPS **solo accesible dentro de tu tailnet**; no uses *Funnel*, que es público).
2. En GitHub: *Settings → Pages → Source: GitHub Actions* y la variable de repositorio `VITE_API_URL` con esa URL.
3. Añade el origen de tu sitio de Pages a CORS: variable de entorno `Cors__AllowedOrigins__1=https://<usuario>.github.io` en el backend.

La API **no tiene autenticación**: su protección es que solo escucha en `localhost` o dentro de tu tailnet. No la expongas a Internet. Nada sensible debe ir en el frontend ni en el repositorio. Pendiente de comprobar: el comportamiento actual de los navegadores al llamar desde un sitio HTTPS público a una URL privada (ver ARCHITECTURE.md).

## Documentación
[ARCHITECTURE.md](ARCHITECTURE.md) · [DESIGN_SYSTEM.md](DESIGN_SYSTEM.md) · [ROADMAP.md](ROADMAP.md)
