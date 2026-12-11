<#
 Entorno de PRUEBAS aislado: base de datos `cyclingcoach_qa`, API en :5163 y frontend en :5174.
 NUNCA toca la base de datos real. Uso:  .\scripts\qa.ps1 up   |   .\scripts\qa.ps1 down
#>
param([Parameter(Mandatory)][ValidateSet("up","down")][string]$Action)
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
$pidFile = Join-Path $root ".qa\pids.txt"
$env_ = @{}; Get-Content .env | ForEach-Object { if ($_ -match '^([^#=]+)=(.*)$') { $env_[$matches[1].Trim()] = $matches[2].Trim() } }
$user = $env_["POSTGRES_USER"]; $pw = $env_["POSTGRES_PASSWORD"]

function Stop-Qa {
  if (Test-Path $pidFile) { Get-Content $pidFile | ForEach-Object { taskkill /PID $_ /T /F 2>&1 | Out-Null }; Remove-Item $pidFile }
  Get-NetTCPConnection -LocalPort 5163,5174 -State Listen -ErrorAction SilentlyContinue | ForEach-Object { Stop-Process -Id $_.OwningProcess -Force -ErrorAction SilentlyContinue }
}
Stop-Qa
if ($Action -eq "down") {
  docker compose exec -T db psql -U $user -d postgres -c "DROP DATABASE IF EXISTS cyclingcoach_qa WITH (FORCE);" | Out-Null
  "QA detenido y base cyclingcoach_qa eliminada."; return
}
New-Item -ItemType Directory -Force .qa | Out-Null
docker compose exec -T db psql -U $user -d postgres -c "DROP DATABASE IF EXISTS cyclingcoach_qa WITH (FORCE);" | Out-Null
docker compose exec -T db psql -U $user -d postgres -c "CREATE DATABASE cyclingcoach_qa;" | Out-Null
$cs = "Host=localhost;Port=5432;Database=cyclingcoach_qa;Username=$user;Password=$pw"
dotnet ef database update --connection $cs --project backend/src/CyclingCoach.Infrastructure --startup-project backend/src/CyclingCoach.Api | Select-Object -Last 2
$env:ConnectionStrings__Default = $cs
$env:ASPNETCORE_URLS = "http://localhost:5163"
$env:Cors__AllowedOrigins__0 = "http://localhost:5174"
$api = Start-Process dotnet -ArgumentList "run --no-launch-profile --project backend\src\CyclingCoach.Api" -PassThru -WindowStyle Hidden
$env:VITE_API_URL = "http://localhost:5163"
# Vite solo admite un servidor de desarrollo por proyecto (el real usa el 5173): QA se compila aparte y se sirve con preview.
Push-Location frontend
npx vite build --outDir ../.qa/dist --emptyOutDir 2>&1 | Select-Object -Last 1
Pop-Location
$web = Start-Process cmd -ArgumentList "/c cd frontend && npx vite preview --outDir ../.qa/dist --port 5174 --strictPort" -PassThru -WindowStyle Hidden
"$($api.Id)`n$($web.Id)" | Set-Content $pidFile
Start-Sleep 14
"QA listo: API http://localhost:5163  ·  UI http://localhost:5174  (BD cyclingcoach_qa)"
