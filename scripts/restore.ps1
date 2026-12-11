<#
 Restaura una copia .sql. SOBRESCRIBE los datos de la base de destino.
 Uso:  .\scripts\restore.ps1 -File backups\cyclingcoach-20261211-1600.sql
       .\scripts\restore.ps1 -File ... -Database cyclingcoach_qa    (para probar una copia sin tocar tus datos)
 Para restaurar sobre tu base real hay que escribir RESTAURAR cuando se pida (o usar -Force).
 Detén antes el backend para que no escriba mientras se restaura.
#>
param([Parameter(Mandatory)][string]$File, [string]$Database, [switch]$Force)
$ErrorActionPreference = "Continue"   # los avisos de progreso de docker van por stderr; se comprueban los códigos de salida a mano
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
if (-not (Test-Path $File)) { throw "No existe el archivo $File" }
$cfg = @{}; Get-Content .env | ForEach-Object { if ($_ -match '^([^#=]+)=(.*)$') { $cfg[$matches[1].Trim()] = $matches[2].Trim() } }
$user = $cfg["POSTGRES_USER"]; $real = if ($cfg["POSTGRES_DB"]) { $cfg["POSTGRES_DB"] } else { "cyclingcoach" }
$target = if ($Database) { $Database } else { $real }

if ($target -eq $real -and -not $Force) {
  "Vas a SOBRESCRIBIR la base de datos real '$target' con $File."
  if ((Read-Host "Escribe RESTAURAR para continuar") -ne "RESTAURAR") { "Cancelado."; return }
}
if ($target -ne $real) {
  docker compose exec -T db psql -U $user -d postgres -c "DROP DATABASE IF EXISTS $target WITH (FORCE);" | Out-Null
  docker compose exec -T db psql -U $user -d postgres -c "CREATE DATABASE $target;" | Out-Null
}
$leaf = Split-Path $File -Leaf
docker compose cp $File "db:/tmp/$leaf" 2>$null
if ($LASTEXITCODE -ne 0) { throw "No se pudo copiar el archivo al contenedor." }
docker compose exec -T db psql -U $user -d $target -v ON_ERROR_STOP=1 -q -f "/tmp/$leaf"
$code = $LASTEXITCODE
docker compose exec -T db rm -f "/tmp/$leaf"
if ($code -ne 0) { throw "La restauración falló (código $code)." }
"Restauración completada en '$target'."
