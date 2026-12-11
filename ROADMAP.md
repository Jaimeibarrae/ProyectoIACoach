# Roadmap

## Fase 0 — Análisis y diseño ✅
- [x] Inspección: proyecto vacío; entorno sin .NET SDK/Docker (instalados con winget: .NET SDK 8.0.428, Docker Desktop 4.102)
- [x] Skills usadas: ui-ux-pro-max, frontend-design, shadcn; revisión visual con Playwright (webapp-testing)
- [x] ARCHITECTURE.md, DESIGN_SYSTEM.md, README.md, validación de GitHub Pages

## Fase 1 — Infraestructura y frontend ✅ (con pendientes de entorno)
- [x] Solución .NET 8 (Domain / Infrastructure / Api / Tests), Serilog, Swagger, errores centralizados, CORS por configuración
- [x] Modelo inicial `Athlete` + `AthleteMetric` (historial inmutable) y migración `InitialCreate`
- [x] `/api/health`, `/api/system/status`, `/api/ollama/models`; cliente Ollama que nunca lanza
- [x] Frontend Vite + React 19 + TS + Tailwind 4 + shadcn (Radix), sidebar con 12 secciones, tema oscuro/claro
- [x] Dashboard con estados vacíos honestos y zonas de potencia calculadas; pantalla de diagnóstico
- [x] docker-compose.yml, CI en GitHub Actions
- [x] 2 pruebas de integración backend; build y lint del frontend; revisión visual desktop/móvil
- [x] WSL2 + Docker operativos; `.env` creado (no versionado), Postgres 16 arriba y migración `InitialCreate` aplicada (2026-12-11). Nota: `dotnet ef database update` necesita `--connection "<cadena>"`; la variable de entorno no se tomó en el design-time.
- [x] Pruebas de frontend con vitest (17: cliente API, fechas, zonas, submuestreo, renderizador Markdown seguro)
- [x] Selección de modelo Ollama y temperatura (UI) en la pantalla del AI Coach

## Fase 2 — Perfil e importación ✅
- [x] Perfil: `GET/PUT /api/athlete`, `GET/POST /api/athlete/metrics` (historial inmutable, validación de rangos), enums como texto en JSON
- [x] Pantalla `/perfil` (datos personales + métricas con historial); `api()` soporta cuerpo JSON, 204 y errores de validación por campo
- [x] 7 pruebas backend (InMemory), build y lint frontend, smoke test contra Postgres real
- [x] Dashboard conectado al perfil real (FTP, W/kg, potencia máx., zonas, evolución); `demo-profile.ts` eliminado; estados vacíos si falta perfil/FTP
- [x] Importación FIT/TCX/CSV: `POST /api/activities/import` (multi-archivo, SHA-256 anti-duplicados, errores por archivo), `GET/DELETE /api/activities`, migración `AddActivities`, resúmenes (potencia, FC, desnivel con histéresis 3 m), pantalla Actividades con arrastrar/soltar; `/api/system/status` ya informa `lastImport`/`storedFiles`. 16 pruebas backend
- [x] Detalle de actividad `/actividades/:id`: 8 KPIs y gráficas de potencia/FC/altitud (Recharts, submuestreo a 600 puntos); verificado con captura de pantalla
- [x] Historial: `GET /api/history?kind=` (actividades + métricas, más reciente primero), pantalla con filtros y agrupación por mes; 19 pruebas backend. Nota: los cambios de datos personales del perfil (nombre, altura…) no se registran todavía, solo las métricas.

**Fase 2 completa**, salvo validar el FIT con archivos reales.
- [ ] Probar con archivos FIT reales de dispositivos (solo probado con FIT generado por el SDK)
- [x] FIT reales validados: 3 archivos de dispositivo importados correctamente (2026-12-11)

## Fase 3 — Análisis deportivo ✅
- [x] Núcleo puro en `Domain/Analysis`: NP (media móvil 30 s; huecos ≤15 s se mantienen, mayores = 0 W), IF, TSS, mejores esfuerzos, CTL/ATL/TSB
- [x] `GET /api/analysis/load` y `/power-curve`; NP/IF/TSS en el detalle; FTP vigente = último con fecha efectiva ≤ fecha de la salida
- [x] Dashboard, Rendimiento y Perfil de potencia con datos reales
- [x] hrTSS **estimado** por FC para salidas sin potencia (no entra en CTL/ATL) y sugerencia de FTP (95 % de la mejor media de 20 min; solo orientativa)

## Fase 4 — Planificación ✅
- [x] Sesiones estructuradas en % FTP (`WorkoutBuilder`), 7 plantillas, TSS estimado; vista previa en el constructor
- [x] Generador de planes de 4–16 semanas determinista (bloques 3+1, descarga, puesta a punto antes de un evento) con pruebas
- [x] Calendario mensual con sesiones y actividades; estado automático (hecha / no realizada / omitida) comparando con las actividades del día
- [x] Exportación a `.ics`

## Fase 5 — Recuperación y adaptación ✅
- [x] Registro diario de sueño, calidad, fatiga, estrés, agujetas y FC en reposo
- [x] Valoración por reglas transparentes (`ReadinessRules`: TSB, subida de CTL, sueño, escalas, FC reposo vs. media) con pruebas; aviso de que no es consejo médico
- [x] "Adaptar mi próxima sesión": convierte la siguiente sesión en recuperación (rojo) o la suaviza (ámbar); solo a petición del usuario

## Fase 6 — AI Coach ✅
- [x] Chat con Ollama (sin streaming), historial, ajustes de modelo/temperatura, contexto con números ya calculados y **sin el nombre del atleta**; el usuario puede ver los datos enviados
- [x] Degradación elegante si Ollama no está disponible o el modelo no está instalado; respuesta con Markdown renderizada sin HTML en bruto
- [x] Verificado con `qwen3.5:latest` real
- [ ] Streaming de la respuesta (un modelo local de 9B tarda ~1 min en responder)

## Fase 7 — Exportación ✅
- [x] CSV (actividades, muestras, métricas, bienestar) con neutralización de fórmulas, `.ics`, copia completa JSON (con o sin muestras)

## Fase 8 — Despliegue y optimización ✅ (salvo lo marcado)
- [x] Migraciones automáticas al arrancar, compresión de respuestas, mejores esfuerzos precalculados por actividad (la curva ya no relee las muestras)
- [x] `Dockerfile` de API y web (nginx), perfil `app` en docker-compose
- [x] `scripts/backup.ps1` y `restore.ps1` (restauración verificada: copia idéntica a la base real), estado de la última copia en Configuración
- [x] `scripts/qa.ps1`: entorno de pruebas aislado (base `cyclingcoach_qa`)
- [x] Workflow de GitHub Pages y CI con pruebas de frontend
- [ ] **Sin verificar:** despliegue real en GitHub Pages (el repositorio aún no tiene commits ni remoto) y acceso desde el móvil con Tailscale
- [ ] **Sin verificar:** llamadas desde un sitio HTTPS público a un backend privado (ver ARCHITECTURE.md)
- [ ] Autenticación de la API (hoy se protege por red: `localhost`/tailnet)
- [ ] Pruebas con PostgreSQL real en CI (las de backend usan EF InMemory; un bug de `DateTime Kind` solo apareció en la ejecución real)
