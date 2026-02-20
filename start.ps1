# Tech Support Scheduler — Start Script
# Запускает Backend (.NET) и Frontend (Vite) одновременно
# Работает корректно под VPN (только localhost, без HTTPS redirect)

param(
    [int]$BackendPort = 5000,
    [int]$FrontendPort = 5173
)

$ErrorActionPreference = "Continue"
$ProjectRoot = $PSScriptRoot

Write-Host ""
Write-Host "========================================" -ForegroundColor Cyan
Write-Host "  Tech Support Scheduler - Launcher" -ForegroundColor Cyan
Write-Host "========================================" -ForegroundColor Cyan
Write-Host ""

# ── 1. Проверка MySQL ──
Write-Host "[1/3] Checking MySQL..." -ForegroundColor Yellow
$mysqlService = Get-Service -Name "MySQL80" -ErrorAction SilentlyContinue
if ($mysqlService -and $mysqlService.Status -ne "Running") {
    Write-Host "  MySQL80 service is stopped. Attempting to start..." -ForegroundColor DarkYellow
    try {
        Start-Process -FilePath "net" -ArgumentList "start MySQL80" -Verb RunAs -Wait -ErrorAction Stop
        Write-Host "  MySQL started." -ForegroundColor Green
    } catch {
        Write-Host "  Could not start MySQL automatically. Please start it manually (admin required)." -ForegroundColor Red
    }
} elseif ($mysqlService) {
    Write-Host "  MySQL is running." -ForegroundColor Green
} else {
    Write-Host "  MySQL80 service not found. Make sure MySQL is installed and running." -ForegroundColor Red
}

# ── 2. Запуск Backend ──
Write-Host ""
Write-Host "[2/3] Starting Backend on http://localhost:$BackendPort ..." -ForegroundColor Yellow

$backendDir = Join-Path $ProjectRoot "backend"
$backendProject = "src\TechSupportScheduler.Api\TechSupportScheduler.Api.csproj"

# Устанавливаем переменные окружения для корректной работы под VPN
$env:ASPNETCORE_URLS = "http://localhost:$BackendPort"
$env:ASPNETCORE_ENVIRONMENT = "Development"
# Отключаем HTTPS redirect (важно для VPN — HTTPS может блокироваться/перехватываться)
$env:ASPNETCORE_HTTPS_PORT = ""

$backendJob = Start-Job -ScriptBlock {
    param($dir, $proj, $port)
    Set-Location $dir
    $env:ASPNETCORE_URLS = "http://localhost:$port"
    $env:ASPNETCORE_ENVIRONMENT = "Development"
    $env:DOTNET_URLS = "http://localhost:$port"
    dotnet run --project $proj --no-launch-profile
} -ArgumentList $backendDir, $backendProject, $BackendPort

Write-Host "  Backend job started (ID: $($backendJob.Id))" -ForegroundColor Green

# ── 3. Запуск Frontend ──
Write-Host ""
Write-Host "[3/3] Starting Frontend on http://localhost:$FrontendPort ..." -ForegroundColor Yellow

$frontendDir = Join-Path $ProjectRoot "client"

$frontendJob = Start-Job -ScriptBlock {
    param($dir, $port)
    Set-Location $dir
    # --host 127.0.0.1 гарантирует привязку только к localhost (безопасно под VPN)
    npx vite --port $port --host 127.0.0.1 --strictPort
} -ArgumentList $frontendDir, $FrontendPort

Write-Host "  Frontend job started (ID: $($frontendJob.Id))" -ForegroundColor Green

# ── Ожидание запуска ──
Write-Host ""
Write-Host "Waiting for services to start..." -ForegroundColor Yellow
Start-Sleep -Seconds 5

# ── Вывод статуса ──
Write-Host ""
Write-Host "========================================" -ForegroundColor Green
Write-Host "  Services Running:" -ForegroundColor Green
Write-Host "  Backend:  http://localhost:$BackendPort/api/health" -ForegroundColor White
Write-Host "  Frontend: http://localhost:$FrontendPort" -ForegroundColor White
Write-Host "========================================" -ForegroundColor Green
Write-Host ""
Write-Host "Press Ctrl+C to stop all services." -ForegroundColor DarkGray
Write-Host ""

# ── Мониторинг — логи обоих процессов ──
try {
    while ($true) {
        # Проверяем, живы ли джобы
        $bState = (Get-Job -Id $backendJob.Id -ErrorAction SilentlyContinue).State
        $fState = (Get-Job -Id $frontendJob.Id -ErrorAction SilentlyContinue).State

        # Выводим новый output
        Receive-Job -Id $backendJob.Id -ErrorAction SilentlyContinue | ForEach-Object {
            Write-Host "[backend]  $_" -ForegroundColor DarkCyan
        }
        Receive-Job -Id $frontendJob.Id -ErrorAction SilentlyContinue | ForEach-Object {
            Write-Host "[frontend] $_" -ForegroundColor DarkMagenta
        }

        if ($bState -eq "Failed") {
            Write-Host ""
            Write-Host "[ERROR] Backend process failed!" -ForegroundColor Red
            Receive-Job -Id $backendJob.Id -ErrorAction SilentlyContinue | Write-Host -ForegroundColor Red
            break
        }
        if ($fState -eq "Failed") {
            Write-Host ""
            Write-Host "[ERROR] Frontend process failed!" -ForegroundColor Red
            Receive-Job -Id $frontendJob.Id -ErrorAction SilentlyContinue | Write-Host -ForegroundColor Red
            break
        }

        Start-Sleep -Seconds 2
    }
} finally {
    # ── Cleanup ──
    Write-Host ""
    Write-Host "Stopping services..." -ForegroundColor Yellow
    Stop-Job -Id $backendJob.Id -ErrorAction SilentlyContinue
    Stop-Job -Id $frontendJob.Id -ErrorAction SilentlyContinue
    Remove-Job -Id $backendJob.Id -Force -ErrorAction SilentlyContinue
    Remove-Job -Id $frontendJob.Id -Force -ErrorAction SilentlyContinue

    # Убиваем дочерние процессы dotnet, если остались
    Get-Process -Name "TechSupportScheduler.Api" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    
    Write-Host "All services stopped." -ForegroundColor Green
}
