# PCMonitor & Análisis Técnico de Core Temp

Este repositorio contiene:
1. **Análisis de ingeniería inversa de `Core Temp.exe`** ([docs/core-temp-analysis.md](docs/core-temp-analysis.md)), obtenido mediante análisis estático y decompilación con **REA + Ghidra 12.1.4** sobre el binario x64 instalado en Windows.
2. **`PCMonitor`**: una aplicación nativa, ligera y sencilla para Windows (.NET 8 WinForms) con estética clásica inspirada en Core Temp, diseñada para monitorear:
   - **Temperatura de CPU** (°C, con lectura directa vía `LibreHardwareMonitorLib` 0.9.6 + `PawnIO` y seguimiento Mín/Máx de sesión)
   - **Temperatura de GPU** (°C, incluyendo tarjetas dedicadas AMD/NVIDIA/Intel)
   - **Consumo de memoria RAM** (GB usados / totales y %)
   - **Control de visibilidad en barra de tareas y bandeja** (ocultar/mostrar icono de la barra de tareas, ocultar/mostrar iconos dinámicos en la bandeja y minimizar/cerrar a bandeja)
   - **Dos iconos numéricos configurables en la bandeja**:
     - Un icono dedicado para la **CPU** (`°`, con parpadeo de alerta en rojo cuando supera los `82 °C`)
     - Un icono combinado para **GPU** (`°`) y **RAM** (`%`)
     - Menú contextual y botón `Configurar iconos` para activar/desactivar mediciones y elegir color de números y fondo (presets, transparente, automático térmico o selector RGB personalizado).

---

## Descargas directas (`downloads/`)

Todos los instaladores y ejecutables compilados listos para descargar están organizados en la carpeta **[`downloads/`](downloads/README.md)**:

- **Windows (x64):** [`downloads/windows/PCMonitor-win-x64.exe`](downloads/windows/PCMonitor-win-x64.exe)
- **Linux Debian/Ubuntu (Instalador `.deb`):** [`downloads/linux/pcmonitor_1.0.0_amd64.deb`](downloads/linux/pcmonitor_1.0.0_amd64.deb)
- **Linux Debian/Ubuntu (Portable `.tar.gz` + `install.sh`):** [`downloads/linux/PCMonitor-linux-x64-portable.tar.gz`](downloads/linux/PCMonitor-linux-x64-portable.tar.gz)

---

## Estructura del repositorio

```text
PCMonitor/
├── README.md
├── PCMonitor.sln
├── downloads/                                # Ejecutables e instaladores listos para descargar
│   ├── README.md
│   ├── windows/
│   │   └── PCMonitor-win-x64.exe
│   └── linux/
│       ├── pcmonitor_1.0.0_amd64.deb
│       └── PCMonitor-linux-x64-portable.tar.gz
├── docs/
│   └── core-temp-analysis.md                 # Cómo funciona Core Temp y sus funciones clave
├── src/
│   └── PCMonitor/
│       ├── PCMonitor.csproj
│       ├── Program.cs
│       ├── app.manifest                      # Solicita elevación UAC (requireAdministrator)
│       ├── Assets/
│       │   └── pc-monitor.ico                # Icono personalizado multi-resolución del ejecutable
│       ├── Models/
│       │   ├── HardwareSnapshot.cs           # Modelo de métricas y clasificación térmica
│       │   ├── MetricRangeTracker.cs         # Registro de valores mínimos y máximos de sesión
│       │   └── TrayIconSettings.cs           # Preferencias de mediciones, colores y alerta CPU
│       ├── Services/
│       │   ├── ISystemMetricsProvider.cs
│       │   ├── MemoryMetricsReader.cs        # Lectura nativa Win32 (GlobalMemoryStatusEx)
│       │   ├── LibreHardwareMetricsProvider.cs # Sensores CPU (PawnIO) / GPU / RAM
│       │   ├── DynamicTrayIconRenderer.cs    # Renderizado vectorial ajustado al recuadro 32x32
│       │   ├── TrayIconSettingsStore.cs      # Persistencia JSON en %LocalAppData%\PCMonitor
│       │   └── WindowVisibilityController.cs # Mostrar/ocultar barra de tareas y bandeja
│       └── UI/
│           ├── MetricCardControl.cs          # Grupo estilo Core Temp (Actual / Mín / Máx)
│           └── MainForm.cs                   # Ventana principal, menús y doble icono en bandeja
└── tests/
    └── PCMonitor.Tests/
        ├── PCMonitor.Tests.csproj
        ├── HardwareSnapshotTests.cs
        ├── LibreHardwareMetricsProviderTests.cs
        ├── MemoryMetricsReaderTests.cs
        ├── MetricRangeTrackerTests.cs
        ├── TrayIconSettingsStoreTests.cs
        ├── TrayIconSettingsTests.cs
        └── WindowVisibilityControllerTests.cs
```

---

## Requisitos y compilación

- **Sistema operativo:** Windows 10 / 11 (x64)
- **Runtime / SDK:** .NET 8 Desktop Runtime (para ejecutar el `.exe` publicado) o .NET 8 SDK (`net8.0-windows`) para compilar.
- **Permisos y driver de CPU (`PawnIO`):** En Windows 11 con Integridad de memoria (HVCI) / Defender activo, el antiguo `WinRing0` queda bloqueado. `PCMonitor` utiliza `LibreHardwareMonitorLib` 0.9.6 con **PawnIO** (`namazso.PawnIO`) y solicita ejecución como Administrador automáticamente mediante `app.manifest` (`requireAdministrator`) para que las mediciones de CPU funcionen directamente desde el arranque.

### Compilar, probar y publicar

```powershell
# Ejecutar tests unitarios
dotnet test PCMonitor.sln -c Release

# Compilar la aplicación
dotnet build src/PCMonitor/PCMonitor.csproj -c Release

# Ejecutar en desarrollo
dotnet run --project src/PCMonitor/PCMonitor.csproj

# Publicar un único .exe portable (puedes copiarlo a Descargas o Escritorio)
dotnet publish src/PCMonitor/PCMonitor.csproj -c Release -o publish
```

### Compilar, empaquetar e instalar en Linux (Debian / Ubuntu x64)

```bash
# Ejecutar tests unitarios de Linux
dotnet test tests/PCMonitor.Linux.Tests/PCMonitor.Linux.Tests.csproj -c Release

# Publicar un único ejecutable autocontenido para Debian/Ubuntu (linux-x64)
dotnet publish src/PCMonitor.Linux/PCMonitor.Linux.csproj -c Release -r linux-x64 -o publish-linux

# Generar paquete instalador nativo Debian/Ubuntu (.deb)
chmod +x packaging/build-deb.sh packaging/install.sh
./packaging/build-deb.sh publish-linux 1.0.0

# Instalar el paquete .deb en Debian / Ubuntu
sudo apt install ./pcmonitor_1.0.0_amd64.deb
```

#### Inicio automático mostrando solo los iconos de la barra
- **Desde la interfaz o la bandeja:** Marca la casilla **`Ejecutar al inicio automáticamente (solo iconos en barra)`** en la ventana principal, en el menú `Opciones` o haciendo clic derecho sobre los iconos de la bandeja. Esto crea/actualiza `~/.config/autostart/pcmonitor.desktop` ejecutando `pcmonitor --minimized`.
- **Desde el instalador por script (`install.sh`):** Si usas el archivo portable `PCMonitor-linux-x64.tar.gz`, ejecuta `./install.sh` (te preguntará si deseas activar el inicio automático en modo solo iconos, o puedes pasar `./install.sh --autostart`).
- **Por línea de comandos:** Puedes lanzar `pcmonitor --minimized` (o `--tray`) para que arranque directamente oculto mostrando únicamente los dos iconos dinámicos en la barra del sistema.


