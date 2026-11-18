# Descargas de PC Monitor (Windows y Linux)

En esta carpeta se encuentran los ejecutables e instaladores compilados listos para descargar e instalar según tu sistema operativo:

```text
downloads/
├── windows/
│   └── PCMonitor-win-x64.exe                 # Ejecutable único portable para Windows 10/11 (x64)
└── linux/
    ├── pcmonitor_1.0.0_amd64.deb             # Instalador nativo (.deb) para Debian / Ubuntu (x64)
    └── PCMonitor-linux-x64-portable.tar.gz   # Ejecutable portable autocontenido + script install.sh
```

---

## 1. Windows 10 / 11 (x64)

- **Archivo:** [`windows/PCMonitor-win-x64.exe`](windows/PCMonitor-win-x64.exe) (`5.1 MB`)
- **Requisitos:** .NET 8 Desktop Runtime (x64) y driver `PawnIO` (`winget install namazso.PawnIO`) para lectura térmica de CPU.
- **Uso:** Descarga `PCMonitor-win-x64.exe` y ejecútalo directamente (solicitará permisos de Administrador automáticamente).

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
