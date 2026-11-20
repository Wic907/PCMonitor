# Descargas de PC Monitor (Windows y Linux)

En esta carpeta se encuentran los ejecutables e instaladores compilados listos para descargar e instalar según tu sistema operativo:

```text
downloads/
├── windows/
│   ├── PCMonitor-Setup-1.0.0.exe             # Instalador gráfico nativo (.exe) para Windows 10/11 (x64)
│   ├── PCMonitor-win-x64-portable.zip        # Ejecutable portable + script instalador (Install-PCMonitor.bat / install.ps1)
│   └── PCMonitor-win-x64.exe                 # Ejecutable único portable directo para Windows 10/11 (x64)
└── linux/
    ├── pcmonitor_1.0.0_amd64.deb             # Instalador nativo (.deb) para Debian / Ubuntu (x64)
    └── PCMonitor-linux-x64-portable.tar.gz   # Ejecutable portable autocontenido + script install.sh
```

---

## 1. Windows 10 / 11 (x64)

- **Requisitos:** .NET 8 Desktop Runtime (x64) y driver `PawnIO` (`winget install namazso.PawnIO`) para lectura térmica de CPU.

### Opción A (Recomendada): Instalador gráfico nativo (`PCMonitor-Setup-1.0.0.exe`)
- **Archivo:** [`windows/PCMonitor-Setup-1.0.0.exe`](windows/PCMonitor-Setup-1.0.0.exe) (`3.7 MB`)
- **Qué incluye:**
  - Instala `PCMonitor.exe` en `C:\Program Files\PCMonitor` y añade accesos directos en el Menú Inicio (modo normal y modo solo iconos en barra) y opcionalmente en el Escritorio.
  - Incluye la casilla **"Iniciar PC Monitor automáticamente al arrancar Windows (solo iconos en la barra)"**, que registra una tarea programada elevada (`PCMonitorAutostart`) con `PCMonitor.exe --minimized` para que arranque de forma autónoma sin bloqueos de UAC ni cortes en batería.
  - Incluye desinstalador nativo desde Configuración / Panel de Control (limpia automáticamente la tarea programada).

### Opción B: Paquete portable con instalador por script (`PCMonitor-win-x64-portable.zip`)
- **Archivo:** [`windows/PCMonitor-win-x64-portable.zip`](windows/PCMonitor-win-x64-portable.zip) (`2.2 MB`)
- **Uso:** Descomprime el ZIP y ejecuta `Install-PCMonitor.bat` (o `powershell -ExecutionPolicy Bypass -File .\install.ps1`) para instalar en `Program Files` y elegir si activar el inicio automático en modo solo iconos.

### Opción C: Ejecutable portable directo (`PCMonitor-win-x64.exe`)
- **Archivo:** [`windows/PCMonitor-win-x64.exe`](windows/PCMonitor-win-x64.exe) (`5.2 MB`)
- **Uso:** Ejecútalo directamente (o con `PCMonitor-win-x64.exe --minimized` para abrir solo los iconos en la bandeja). También puedes activar o desactivar el inicio automático desde la ventana principal o clic derecho en los iconos de la bandeja.

---

## 2. Linux — Debian / Ubuntu (x64)

No requieren tener .NET instalado (son autocontenidos).

### Opción A (Recomendada): Paquete instalador `.deb`
- **Archivo:** [`linux/pcmonitor_1.0.0_amd64.deb`](linux/pcmonitor_1.0.0_amd64.deb) (`27 MB`)
- **Instalación:**
  ```bash
  sudo apt install ./pcmonitor_1.0.0_amd64.deb
  ```
- **Uso:** Búscalo como **PC Monitor** en tu menú de aplicaciones o ejecuta `pcmonitor` en la terminal. Desde la ventana o el icono de la bandeja puedes marcar **"Ejecutar al inicio automáticamente (solo iconos en barra)"**.

### Opción B: Ejecutable portable + instalador por script (`.tar.gz`)
- **Archivo:** [`linux/PCMonitor-linux-x64-portable.tar.gz`](linux/PCMonitor-linux-x64-portable.tar.gz) (`36 MB`)
- **Uso directo o instalación interactiva:**
  ```bash
  tar -xzvf PCMonitor-linux-x64-portable.tar.gz
  # Ejecutar directamente sin instalar:
  ./PCMonitor
  # O instalar en el sistema con opción de inicio automático en bandeja:
  ./install.sh
  ```
