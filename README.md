# PCMonitor & Análisis Técnico de Core Temp

Este repositorio contiene:
1. **Análisis de ingeniería inversa de `Core Temp.exe`** ([docs/core-temp-analysis.md](docs/core-temp-analysis.md)), obtenido mediante análisis estático y decompilación con **REA + Ghidra 12.1.4** sobre el binario x64 instalado en Windows.
2. **`PCMonitor`**: una aplicación nativa, ligera y sencilla para Windows (.NET 8 WinForms) inspirada en la arquitectura observada en Core Temp, diseñada para monitorear:
   - **Temperatura de CPU** (°C)
   - **Temperatura de GPU** (°C)
   - **Consumo de memoria RAM** (GB usados / totales y %)
   - **Control de visibilidad en la barra de tareas y bandeja del sistema** (ocultar/mostrar icono en la barra de tareas, ocultar/mostrar icono dinámico en la bandeja del sistema y minimizar a bandeja).

---

## Estructura del repositorio

```text
pc-monitor/
├── README.md
├── PCMonitor.sln
├── docs/
│   └── core-temp-analysis.md        # Cómo funciona Core Temp y sus funciones clave
├── src/
│   └── PCMonitor/
│       ├── PCMonitor.csproj
│       ├── Program.cs
│       ├── Models/
│       │   └── HardwareSnapshot.cs  # Modelo de métricas y estado térmico
│       ├── Services/
│       │   ├── ISystemMetricsProvider.cs
│       │   ├── MemoryMetricsReader.cs          # Lectura nativa Win32 (GlobalMemoryStatusEx)
│       │   ├── LibreHardwareMetricsProvider.cs # Lectura de sensores CPU/GPU/RAM
│       │   ├── DynamicTrayIconRenderer.cs      # Renderizado GDI de icono con temperatura
│       │   └── WindowVisibilityController.cs   # Mostrar/ocultar barra de tareas y bandeja
│       └── UI/
│           ├── MetricCardControl.cs            # Tarjeta reutilizable de métrica
│           └── MainForm.cs                     # Ventana principal de monitoreo
└── tests/
    └── PCMonitor.Tests/
        ├── PCMonitor.Tests.csproj
        ├── MemoryMetricsReaderTests.cs
        ├── HardwareSnapshotTests.cs
        └── WindowVisibilityControllerTests.cs
```

---

## Requisitos y compilación

- **Sistema operativo:** Windows 10 / 11 (x64)
- **SDK:** .NET 8 SDK (`net8.0-windows`)
- **Permisos:** Para leer sensores MSR de temperatura de CPU (especialmente AMD Ryzen / Intel), Windows requiere ejecutar la aplicación como **Administrador** (al igual que Core Temp carga su driver `ALSysIO64.sys`). La aplicación incluye un botón integrado para reiniciarse con permisos elevados si el sensor de CPU no está accesible.

### Compilar y probar

```powershell
# Ejecutar tests unitarios
dotnet test

# Compilar la aplicación
dotnet build src/PCMonitor/PCMonitor.csproj -c Release

# Ejecutar en desarrollo
dotnet run --project src/PCMonitor/PCMonitor.csproj

# Publicar un único .exe portable (puedes copiarlo a Descargas o Escritorio)
dotnet publish src/PCMonitor/PCMonitor.csproj -c Release -o publish
```
