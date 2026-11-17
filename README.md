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

## Estructura del repositorio

```text
PCMonitor/
├── README.md
├── PCMonitor.sln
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

### Compilar y publicar para Linux (Debian / Ubuntu x64)

```bash
# Ejecutar tests unitarios de Linux
dotnet test tests/PCMonitor.Linux.Tests/PCMonitor.Linux.Tests.csproj -c Release

# Publicar un único ejecutable autocontenido para Debian/Ubuntu (linux-x64)
dotnet publish src/PCMonitor.Linux/PCMonitor.Linux.csproj -c Release -r linux-x64 -o publish-linux
```

