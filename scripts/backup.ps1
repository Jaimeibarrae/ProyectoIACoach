<#
 Copia de seguridad de la base de datos (pg_dump) en .\backups\cyclingcoach-AAAAMMDD-HHMM.sql
 Uso:  .\scripts\backup.ps1            (conserva las 14 últimas copias automáticas)
       .\scripts\backup.ps1 -Keep 30
 Solo borra copias antiguas con el patrón cyclingcoach-*.sql; nunca otros archivos.
#>
param([int]$Keep = 14)
$ErrorActionPreference = "Continue"   # los avisos de progreso de docker van por stderr; se comprueban los códigos de salida a mano
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$cfg = @{}; Get-Content .env | ForEach-Object { if ($_ -match '^([^#=]+)=(.*)$') { $cfg[$matches[1].Trim()] = $matches[2].Trim() } }
$user = $cfg["POSTGRES_USER"]; $db = if ($cfg["POSTGRES_DB"]) { $cfg["POSTGRES_DB"] } else { "cyclingcoach" }

New-Item -ItemType Directory -Force backups | Out-Null
$name = "cyclingcoach-$(Get-Date -Format 'yyyyMMdd-HHmm').sql"
# El volcado se genera DENTRO del contenedor y se copia con docker cp: así no pasa por la tubería de PowerShell (que cambiaría la codificación).
docker compose exec -T db sh -c "pg_dump -U $user -d $db --clean --if-exists -f /tmp/$name"
if ($LASTEXITCODE -ne 0) { throw "pg_dump falló. ¿Está el contenedor en marcha (docker compose up -d)?" }
docker compose cp "db:/tmp/$name" "backups/$name" 2>$null
if ($LASTEXITCODE -ne 0) { throw "No se pudo copiar la copia desde el contenedor." }
docker compose exec -T db rm -f "/tmp/$name"

$file = Join-Path "backups" $name
if (-not (Test-Path $file) -or (Get-Item $file).Length -lt 1000 -or -not (Select-String -Path $file -Pattern "PostgreSQL database dump complete" -Quiet)) { throw "La copia $name parece incompleta; no se borró nada." }
"Copia creada: $file ({0:N1} MB)" -f ((Get-Item $file).Length / 1MB)

Get-ChildItem backups -Filter "cyclingcoach-*.sql" | Sort-Object LastWriteTime -Descending | Select-Object -Skip $Keep | ForEach-Object { Remove-Item $_.FullName; "Eliminada copia antigua: $($_.Name)" }
