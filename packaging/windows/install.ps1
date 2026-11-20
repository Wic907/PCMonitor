param(
    [switch]$Autostart,
    [switch]$NoAutostart,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'

# Auto-elevate to Administrator if needed
$principal = New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    $argList = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"")
    if ($Autostart) { $argList += '-Autostart' }
    if ($NoAutostart) { $argList += '-NoAutostart' }
    if ($Uninstall) { $argList += '-Uninstall' }
    Start-Process powershell.exe -Verb RunAs -ArgumentList $argList
    exit 0
}

$InstallDir = Join-Path $env:ProgramFiles 'PCMonitor'
$InstalledExe = Join-Path $InstallDir 'PCMonitor.exe'
$TaskName = 'PCMonitorAutostart'
$StartMenuDir = Join-Path $env:ProgramData 'Microsoft\Windows\Start Menu\Programs\PC Monitor'

if ($Uninstall) {
    Write-Host 'Desinstalando PC Monitor...' -ForegroundColor Yellow
    Get-Process -Name 'PCMonitor' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    if (Test-Path $InstalledExe) {
        Start-Process -FilePath $InstalledExe -ArgumentList '--unregister-autostart' -Wait -WindowStyle Hidden | Out-Null
    }
    schtasks.exe /Delete /TN $TaskName /F 2>$null | Out-Null
    if (Test-Path $StartMenuDir) { Remove-Item -Recurse -Force $StartMenuDir }
    if (Test-Path $InstallDir) { Remove-Item -Recurse -Force $InstallDir }
    Write-Host 'PC Monitor ha sido desinstalado correctamente.' -ForegroundColor Green
    exit 0
}

$ScriptDir = Split-Path -Parent $PSCommandPath
$Candidates = @(
    (Join-Path $ScriptDir 'PCMonitor.exe'),
    (Join-Path $ScriptDir 'PCMonitor-win-x64.exe'),
    (Join-Path $ScriptDir '..\..\publish-win\PCMonitor.exe'),
    (Join-Path $ScriptDir '..\..\downloads\windows\PCMonitor-win-x64.exe')
)

$BinarySource = $Candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $BinarySource) {
    Write-Error 'No se encontró PCMonitor.exe ni PCMonitor-win-x64.exe junto al instalador.'
    exit 1
}

Write-Host "Instalando PC Monitor en $InstallDir..." -ForegroundColor Cyan
Get-Process -Name 'PCMonitor' -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
Copy-Item -Force $BinarySource $InstalledExe

# Start Menu shortcuts
New-Item -ItemType Directory -Force -Path $StartMenuDir | Out-Null
$WshShell = New-Object -ComObject WScript.Shell

$ShortcutNormal = $WshShell.CreateShortcut((Join-Path $StartMenuDir 'PC Monitor.lnk'))
$ShortcutNormal.TargetPath = $InstalledExe
$ShortcutNormal.WorkingDirectory = $InstallDir
$ShortcutNormal.IconLocation = "$InstalledExe,0"
$ShortcutNormal.Save()

$ShortcutTray = $WshShell.CreateShortcut((Join-Path $StartMenuDir 'PC Monitor (Solo iconos en barra).lnk'))
$ShortcutTray.TargetPath = $InstalledExe
$ShortcutTray.Arguments = '--minimized'
$ShortcutTray.WorkingDirectory = $InstallDir
$ShortcutTray.IconLocation = "$InstalledExe,0"
$ShortcutTray.Save()

# Autostart decision
$EnableAutostart = $false
if ($Autostart) {
    $EnableAutostart = $true
} elseif ($NoAutostart) {
    $EnableAutostart = $false
} else {
    $reply = Read-Host '¿Deseas que PC Monitor se inicie automáticamente al arrancar Windows mostrando solo los iconos en la barra? [S/n]'
    if ([string]::IsNullOrWhiteSpace($reply) -or $reply -match '^[SsYy]$') {
        $EnableAutostart = $true
    }
}

if ($EnableAutostart) {
    $proc = Start-Process -FilePath $InstalledExe -ArgumentList '--register-autostart' -Wait -PassThru -WindowStyle Hidden
    if ($proc.ExitCode -eq 0) {
        Write-Host 'Inicio automático activado en modo solo iconos (Programador de tareas + Registro de Inicio).' -ForegroundColor Green
    } else {
        Write-Warning "No se pudo registrar la tarea de inicio automático (código $($proc.ExitCode))."
    }
} else {
    Start-Process -FilePath $InstalledExe -ArgumentList '--unregister-autostart' -Wait -WindowStyle Hidden | Out-Null
    Write-Host 'Inicio automático no activado (puedes activarlo cuando quieras desde la ventana o el menú de bandeja).' -ForegroundColor Yellow
}

Write-Host 'Instalación completada. Puedes abrir PC Monitor desde el Menú Inicio.' -ForegroundColor Green
