# PCMonitor (Windows & Linux) + Análisis Técnico de Core Temp

Este repositorio contiene:
1. **Análisis de ingeniería inversa de `Core Temp.exe`** ([docs/core-temp-analysis.md](docs/core-temp-analysis.md)), obtenido mediante análisis estático y decompilación con **REA + Ghidra 12.1.4** sobre el binario x64 instalado en Windows.
2. **`PCMonitor` para Windows 10/11 (.NET 8 WinForms)** y **`PCMonitor.Linux` para Debian / Ubuntu (.NET 8 Avalonia UI + SkiaSharp)**: una aplicación de escritorio ligera con estética inspirada en Core Temp, diseñada para monitorear en tiempo real:
   - **Temperatura de CPU (`°C`)** con registro de valores **Actual / Mín / Máx** de la sesión:
     - **Windows:** lectura directa vía `LibreHardwareMonitorLib` 0.9.6 + driver **`PawnIO`** (`namazso.PawnIO`).
     - **Linux:** lectura directa del kernel desde `/sys/class/hwmon` (`coretemp`, `k10temp`, `zenpower`, `x86_pkg_temp`, etc.), `/sys/class/thermal` y modelo desde `/proc/cpuinfo`.
   - **Temperatura de GPU (`°C`)** con seguimiento **Actual / Mín / Máx**:
     - **Windows:** sensores de GPU dedicadas e integradas (AMD / NVIDIA / Intel) vía `LibreHardwareMonitorLib`.
     - **Linux:** consulta automática a `nvidia-smi` (tarjetas NVIDIA) o sensores `/sys/class/hwmon` + `/sys/class/drm` (`amdgpu`, `radeon`, `i915`, `xe`, `nouveau`).
   - **Consumo de memoria RAM** (GB en uso / GB totales y porcentaje `%` con **Actual / Mín / Máx**):
     - **Windows:** API nativa Win32 `GlobalMemoryStatusEx`.
     - **Linux:** lectura directa de `/proc/meminfo` (`MemTotal` y `MemAvailable`).
   - **Dos iconos numéricos dinámicos en la bandeja del sistema (System Tray / AppIndicator)**:
     - **Icono 1 (CPU):** muestra los grados de la CPU (`°`) y **parpadea en rojo** automáticamente cuando supera el umbral crítico de **`82 °C`**.
     - **Icono 2 (GPU / RAM):** muestra de forma combinada la temperatura de GPU (`°`) y el porcentaje de RAM (`%`).
     - **Personalización:** menú contextual y botón `Configurar iconos` para activar/desactivar qué métricas se muestran y elegir el color de texto y de fondo (presets de color, fondo transparente, color automático según nivel térmico o RGB personalizado).
   - **Control de visibilidad e inicio automático en modo silencioso (solo iconos en barra)**:
     - Ocultar o mostrar el icono de la ventana en la barra de tareas.
     - Ocultar a la bandeja al minimizar o al cerrar la ventana.
     - **Inicio automático autónomo en Windows y Linux (`--minimized` / `--tray`):** opción integrada en la ventana principal, menú `Opciones`, menú de bandeja e instaladores para ejecutar `PCMonitor` automáticamente al iniciar sesión mostrando **únicamente los iconos en la barra**:
       - En **Windows:** registra una tarea en el Programador de tareas (`PCMonitorAutostart`) con privilegios elevados (`HighestAvailable`) y `--minimized` para arrancar de forma autónoma sin que el UAC lo bloquee (y sin restricciones con batería).
       - En **Linux:** gestiona `~/.config/autostart/pcmonitor.desktop` ejecutando `/usr/bin/pcmonitor --minimized`.

---

## Descargas directas (`downloads/`)

Todos los ejecutables e instaladores compilados están listos para descargar en la carpeta **[`downloads/`](downloads/README.md)**:

| Plataforma | Archivo en el repositorio | Tipo | Tamaño aprox. |
| :--- | :--- | :--- | :--- |
| **Windows 10 / 11 (x64)** | [`downloads/windows/PCMonitor-Setup-1.0.0.exe`](downloads/windows/PCMonitor-Setup-1.0.0.exe) | **Instalador gráfico nativo** (Inno Setup + inicio automático) | `3.7 MB` |
| **Windows 10 / 11 (x64)** | [`downloads/windows/PCMonitor-win-x64-portable.zip`](downloads/windows/PCMonitor-win-x64-portable.zip) | Portable `.exe` + script `Install-PCMonitor.bat` / `install.ps1` | `2.2 MB` |
| **Windows 10 / 11 (x64)** | [`downloads/windows/PCMonitor-win-x64.exe`](downloads/windows/PCMonitor-win-x64.exe) | Ejecutable único portable directo (`.exe`) | `5.2 MB` |
| **Linux Debian / Ubuntu (x64)** | [`downloads/linux/pcmonitor_1.0.0_amd64.deb`](downloads/linux/pcmonitor_1.0.0_amd64.deb) | **Instalador nativo** Debian/Ubuntu (`.deb`) | `27 MB` |
| **Linux Debian / Ubuntu (x64)** | [`downloads/linux/PCMonitor-linux-x64-portable.tar.gz`](downloads/linux/PCMonitor-linux-x64-portable.tar.gz) | Binario autocontenido + `install.sh` (`.tar.gz`) | `36 MB` |

---

## Cómo funciona la aplicación por dentro

1. **Ciclo de muestreo (1 segundo):**
   Un temporizador consulta `ISystemMetricsProvider.ReadSnapshot()` cada `1000 ms`, obteniendo un `HardwareSnapshot` inmutable con temperaturas, diagnósticos de sensor y estado de RAM.
2. **Clasificación térmica y de memoria (`HardwareSnapshot`):**
   - Temperatura: **Normal** (`< 65 °C`, verde), **Templado / Warm** (`65 °C – 81.9 °C`, ámbar), **Caliente / Hot** (`>= 82 °C`, rojo).
   - Memoria RAM: **Normal** (`< 70%`), **Warm** (`70% – 87.9%`), **Hot** (`>= 88%`).
3. **Seguimiento de sesión (`MetricRangeTracker`):**
   Registra los valores mínimos y máximos observados de CPU, GPU y RAM desde que se abrió la aplicación (reiniciables desde `Archivo -> Reiniciar Mín/Máx`).
4. **Renderizado vectorial de iconos en bandeja:**
   - En Windows (`DynamicTrayIconRenderer`) se dibuja sobre un lienzo GDI+ de `32x32` convirtiéndolo a `HICON` y liberando el handle nativo en cada actualización.
   - En Linux (`SkiaTrayIconRenderer`) se mide el contorno exacto de los glifos con `SkiaSharp` sobre un lienzo de `64x64` y se actualiza el `TrayIcon` (`StatusNotifierItem` / D-Bus).
5. **Persistencia de preferencias (`TrayIconSettingsStore`):**
   Guarda automáticamente los colores y métricas activas en JSON (`%LocalAppData%\PCMonitor\tray-settings.json` en Windows y `~/.local/share/PCMonitor/tray-settings.json` en Linux).

---

## Estructura del repositorio

```text
PCMonitor/
├── README.md
├── PCMonitor.sln
├── .github/
│   └── workflows/
│       ├── build-windows.yml                 # CI en Windows (tests + Inno Setup + portable ZIP)
│       └── build-linux.yml                   # CI en Linux (tests + .deb + .tar.gz)
├── downloads/                                # Ejecutables e instaladores listos para descargar
│   ├── README.md
│   ├── windows/
│   │   ├── PCMonitor-Setup-1.0.0.exe
│   │   ├── PCMonitor-win-x64-portable.zip
│   │   └── PCMonitor-win-x64.exe
│   └── linux/
│       ├── pcmonitor_1.0.0_amd64.deb
│       └── PCMonitor-linux-x64-portable.tar.gz
├── packaging/                                # Scripts de empaquetado e instalación
│   ├── build-deb.sh                          # Genera pcmonitor_1.0.0_amd64.deb (Linux)
│   ├── install.sh                            # Instalador interactivo Linux
│   └── windows/
│       ├── PCMonitor.iss                     # Script Inno Setup 6 (PCMonitor-Setup-1.0.0.exe)
│       ├── install.ps1                       # Instalador interactivo PowerShell (Windows)
│       └── Install-PCMonitor.bat             # Lanzador directo para install.ps1
├── docs/
│   └── core-temp-analysis.md                 # Ingeniería inversa detallada de Core Temp
├── src/
│   ├── PCMonitor/                            # Aplicación nativa Windows (.NET 8 WinForms)
│   │   ├── PCMonitor.csproj
│   │   ├── Program.cs                        # Soporte de arranque en bandeja (--minimized)
│   │   ├── app.manifest                      # Solicita elevación UAC (requireAdministrator)
│   │   ├── Assets/
│   │   │   └── pc-monitor.ico                # Icono personalizado del ejecutable
│   │   ├── Models/                           # Modelos compartidos entre Windows y Linux
│   │   │   ├── HardwareSnapshot.cs
│   │   │   ├── MetricRangeTracker.cs
│   │   │   └── TrayIconSettings.cs
│   │   ├── Services/
│   │   │   ├── ISystemMetricsProvider.cs
│   │   │   ├── MemoryMetricsReader.cs
│   │   │   ├── LibreHardwareMetricsProvider.cs
│   │   │   ├── DynamicTrayIconRenderer.cs
│   │   │   ├── TrayIconSettingsStore.cs
│   │   │   ├── WindowsAutostartService.cs    # Tarea programada elevada (schtasks + --minimized)
│   │   │   └── WindowVisibilityController.cs
│   │   └── UI/
│   │       ├── MetricCardControl.cs
│   │       └── MainForm.cs
│   └── PCMonitor.Linux/                      # Aplicación nativa Linux (.NET 8 Avalonia + SkiaSharp)
│       ├── PCMonitor.Linux.csproj
│       ├── Program.cs
│       ├── App.axaml / App.axaml.cs          # Soporte de arranque en bandeja (--minimized)
│       ├── Services/
│       │   ├── LinuxCpuMetricsReader.cs      # Lectura CPU (/proc/cpuinfo, hwmon, thermal_zone)
│       │   ├── LinuxGpuMetricsReader.cs      # Lectura GPU (nvidia-smi, amdgpu/i915 hwmon/drm)
│       │   ├── LinuxMemoryMetricsReader.cs   # Lectura RAM (/proc/meminfo)
│       │   ├── LinuxSystemMetricsProvider.cs # Implementación Linux de ISystemMetricsProvider
│       │   ├── LinuxAutostartService.cs      # Gestión de ~/.config/autostart/pcmonitor.desktop
│       │   └── SkiaTrayIconRenderer.cs       # Renderizado de iconos dinámicos con SkiaSharp
│       └── UI/
│           ├── MetricCardView.axaml(.cs)
│           └── MainWindow.axaml(.cs)
└── tests/
    ├── PCMonitor.Tests/                      # Tests unitarios del proyecto Windows (incluye autostart)
    └── PCMonitor.Linux.Tests/                # Tests unitarios de sensores, iconos y autostart Linux
```

---

## Instalación y compilación en Windows (10 / 11 x64)

- **Requisitos:** .NET 8 Desktop Runtime (para ejecutar la app) o .NET 8 SDK para compilar, y el driver **`PawnIO`** (`winget install namazso.PawnIO`) para que Windows 11 con HVCI / Defender permita leer los MSR térmicos de la CPU.

### 1. Instalar directamente desde `downloads/windows/`

- **Instalador gráfico nativo (recomendado):** ejecuta [`downloads/windows/PCMonitor-Setup-1.0.0.exe`](downloads/windows/PCMonitor-Setup-1.0.0.exe). Durante el asistente puedes dejar marcada la opción **"Iniciar PC Monitor automáticamente al arrancar Windows (solo iconos en la barra)"**.
- **Instalador por script:** descomprime [`downloads/windows/PCMonitor-win-x64-portable.zip`](downloads/windows/PCMonitor-win-x64-portable.zip) y haz doble clic en `Install-PCMonitor.bat` (o ejecuta `.\install.ps1 -Autostart` en PowerShell).

### 2. Configurar inicio automático mostrando solo los iconos de la barra en Windows

Al igual que en Linux, puedes activar o desactivar el arranque autónomo en cualquier momento desde:
- La casilla **`Ejecutar al inicio automáticamente (solo iconos en barra)`** en la ventana principal.
- El menú superior **`Opciones -> Iniciar automáticamente al arrancar (solo iconos)`**.
- El menú contextual haciendo **clic derecho sobre los iconos de la bandeja** (`Iniciar al arrancar (solo iconos)`).
- Por línea de comandos: `PCMonitor.exe --minimized` (o `--tray`, `--hidden`, `-m`).

### 3. Compilar y generar el instalador desde el código fuente

```powershell
# Ejecutar tests unitarios
dotnet test PCMonitor.sln -c Release

# Compilar y publicar un único .exe portable
dotnet publish src/PCMonitor/PCMonitor.csproj -c Release -r win-x64 -o publish-win

# Compilar el instalador gráfico con Inno Setup 6
iscc /DAppVersion=1.0.0 /DPublishDir=..\..\publish-win /DOutputDirPath=..\.. packaging\windows\PCMonitor.iss
```

---

## Instalación y compilación en Linux (Debian / Ubuntu x64)

Los paquetes de Linux son **autocontenidos** (incluyen el runtime de .NET 8 y SkiaSharp sin dependencias externas).

### 1. Instalar directamente desde `downloads/linux/`

- **Con el paquete `.deb` (recomendado en Debian/Ubuntu):**
  ```bash
  sudo apt install ./downloads/linux/pcmonitor_1.0.0_amd64.deb
  ```
  Esto instala el binario en `/opt/pcmonitor/PCMonitor`, el comando global `/usr/bin/pcmonitor` y la entrada en el menú de aplicaciones del sistema.

- **Con el archivo portable `.tar.gz` y el script interactivo:**
  ```bash
  tar -xzvf downloads/linux/PCMonitor-linux-x64-portable.tar.gz
  ./install.sh
  ```

### 2. Configurar inicio automático mostrando solo los iconos de la barra

Puedes elegir que **PC Monitor** arranque automáticamente al iniciar sesión en Linux mostrando **únicamente los dos iconos en la barra del sistema** (sin abrir la ventana principal ni ocupar espacio en la barra de tareas):

1. **Desde la interfaz gráfica o los iconos de la barra:**
   - Marca la casilla **`Ejecutar al inicio automáticamente (solo iconos en barra)`** en la ventana principal, en el menú superior `Opciones`, o haciendo clic derecho sobre cualquiera de los iconos de la bandeja (`Iniciar al arrancar (solo iconos)`).
   - Esto crea automáticamente el archivo `~/.config/autostart/pcmonitor.desktop` configurado con `Exec=/usr/bin/pcmonitor --minimized`.
2. **Durante la instalación con `install.sh`:**
   - Responde `S` cuando el instalador pregunte si deseas activar el inicio automático en modo solo iconos, o ejecuta `./install.sh --autostart`.
3. **Por línea de comandos:**
   - Ejecuta `pcmonitor --minimized` (también admite `--tray`, `--hidden` o `-m`). Para abrir la ventana en cualquier momento, haz clic sobre el icono de la barra.

> **Nota para usuarios de Ubuntu (GNOME):** Si utilizas el escritorio GNOME estándar de Ubuntu, asegúrate de tener activa la extensión de indicadores de bandeja (`sudo apt install gnome-shell-extension-appindicator`) para que el panel superior muestre los iconos dinámicos. En KDE Plasma, XFCE, Cinnamon o MATE se muestran de serie.

### 3. Compilar y empaquetar desde el código fuente en Linux

```bash
# Ejecutar los 14 tests unitarios de Linux
dotnet test tests/PCMonitor.Linux.Tests/PCMonitor.Linux.Tests.csproj -c Release

# Publicar el ejecutable único autocontenido (linux-x64)
dotnet publish src/PCMonitor.Linux/PCMonitor.Linux.csproj -c Release -r linux-x64 -o publish-linux

# Construir el paquete instalador .deb
chmod +x packaging/build-deb.sh packaging/install.sh
./packaging/build-deb.sh publish-linux 1.0.0
```
