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
$ShortcutNormal.IconLocation = "$InstalledExe,0"
$ShortcutNormal.Save()

$ShortcutTray = $WshShell.CreateShortcut((Join-Path $StartMenuDir 'PC Monitor (Solo iconos en barra).lnk'))
$ShortcutTray.TargetPath = $InstalledExe
$ShortcutTray.Arguments = '--minimized'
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
    $EscapedExe = [System.Security.SecurityElement]::Escape($InstalledExe)
    $TaskXml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>Inicia PC Monitor automáticamente al arrancar Windows.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <GroupId>S-1-5-32-545</GroupId>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>false</StartWhenAvailable>
    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>$EscapedExe</Command>
      <Arguments>--minimized</Arguments>
    </Exec>
  </Actions>
</Task>
"@
    $TempXml = Join-Path $env:TEMP "pcmonitor-task-$([Guid]::NewGuid().ToString('N')).xml"
    try {
        [System.IO.File]::WriteAllText($TempXml, $TaskXml, [System.Text.Encoding]::Unicode)
        schtasks.exe /Create /TN $TaskName /XML $TempXml /F | Out-Null
        Write-Host 'Inicio automático activado en modo solo iconos (Programador de tareas con privilegios elevados).' -ForegroundColor Green
    } finally {
        if (Test-Path $TempXml) { Remove-Item -Force $TempXml }
    }
} else {
    schtasks.exe /Delete /TN $TaskName /F 2>$null | Out-Null
    Write-Host 'Inicio automático no activado (puedes activarlo cuando quieras desde la ventana o el menú de bandeja).' -ForegroundColor Yellow
}

Write-Host 'Instalación completada. Puedes abrir PC Monitor desde el Menú Inicio.' -ForegroundColor Green
