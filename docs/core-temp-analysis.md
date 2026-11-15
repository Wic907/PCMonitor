# Análisis Técnico: Cómo funciona Core Temp (`Core Temp.exe`)

Este documento resume las observaciones reales obtenidas mediante inspección estática de PE y decompilación con **REA + Ghidra 12.1.4** sobre el binario instalado en `C:\Program Files\Core Temp\Core Temp.exe`.

- **Formato:** PE32+ (`x86_64` / `amd64`), `1,980,432` bytes
- **SHA-256:** `2b71f05ae03993012d11434997ffd420794ad55e7c70268c4b9295fab0a71e54`
- **Lenguaje / UI:** C++ nativo con Win32 API (`USER32.dll`, `GDI32.dll`, `gdiplus.dll`, `COMCTL32.dll`), sin Electron ni .NET.
- **Funciones analizadas en Ghidra:** `4,707` procedimientos, `3,558` cadenas definidas.
- **Firma digital:** PKCS#7 a nombre de `ALCPU` (certificado emitido por `SSL.com EV Code Signing Intermediate CA ECC R2`).

---

## 1. Arquitectura general y punto de entrada (`wWinMain` @ `0x14006cb20`)

La función principal `FUN_14006cb20` (`0x14006cb20`) orquesta el ciclo de vida completo de la aplicación:

1. **Metadatos y recursos:** Lee la versión del ejecutable con `GetFileVersionInfoW` / `VerQueryValueW` y carga cadenas/aceleradores de UI (`LoadStringW`, `LoadAcceleratorsW`).
2. **Inicialización gráfica:** Inicia GDI+ (`GdiplusStartup`) e `InitCommonControlsEx`.
3. **Configuración persistente:** Lee `CoreTemp.ini` (parámetros como `SingleInstance`, `DarkMode`, `ReadInt`, `Minimized`, `CloseToSystray`, `HideTaskbarButton`, `SnmpSharedMemory`, `Plugins`).
4. **Inicialización de hardware y driver:** Llama a `FUN_140073950`, que prepara la detección de CPU y sensores.
5. **Memoria compartida (IPC):** Publica dos objetos de memoria mapeada (`CoreTempMappingObject` y `CoreTempMappingObjectEx`, y sus variantes `Global\...` si `SnmpSharedMemory` está activo) para que plugins o aplicaciones externas lean las temperaturas en tiempo real.
6. **Controlador de bandeja y plugins:** Crea el gestor de iconos del área de notificación y carga extensiones desde `\plugins\*.*`.
7. **Bucle de mensajes Win32:** Si `Minimized=1`, minimiza la ventana con `ShowWindow(hWnd, SW_MINIMIZE)` (`6`) y entra al bucle `GetMessageW` / `TranslateMessage` / `DispatchMessageW`.

---

## 2. Cómo mide la temperatura de la CPU (Driver de kernel + IOCTL)

En Windows, un proceso en modo usuario no puede ejecutar instrucciones privilegiadas como `RDMSR` (para leer los registros térmicos *Model-Specific Registers* de procesadores Intel/AMD). Core Temp resuelve esto con un driver de kernel propio:

### A. Carga dinámica del driver (`FUN_1400864a0` @ `0x1400864a0`)
1. Obtiene la ruta del ejecutable con `GetModuleFileNameW` y busca el binario del driver (`ALSysIO64.sys` o `ALSysIO64Legacy.sys`) con `FindFirstFileW`.
2. Intenta abrir el dispositivo `\\.\ALSysIO` mediante `CreateFileW`.
3. Si aún no está activo, se conecta al **Service Control Manager** (`OpenSCManagerW`), detiene y elimina cualquier servicio previo `ALSysIO` (`OpenServiceW`, `ControlService(..., SERVICE_CONTROL_STOP, ...)`, `DeleteService`), lo registra como driver de kernel (`CreateServiceW(..., SERVICE_KERNEL_DRIVER, SERVICE_DEMAND_START, ...)`) y lo arranca (`StartServiceW`), reintentando hasta 16 veces (`< 0x10`).

### B. Apertura de handle (`FUN_140094430` @ `0x140094430`)
Abre el dispositivo `\\.\ALSysIO` con hasta 3 intentos separados por `Sleep(5)` y almacena el `HANDLE` global en `DAT_1401914b0`.

### C. Lectura y escritura de bajo nivel (`DeviceIoControl`)
- **Lectura (`FUN_140093370` @ `0x140093370`):**
  Envía el código **IOCTL `0x9c402604`** con un `DWORD` de entrada (4 bytes) y recibe 8 bytes (`EDX:EAX`), devolviendo ambos `DWORD` al llamador (`*param_2` y `*param_3`) antes de cerrar el `HANDLE`.
- **Escritura (`FUN_140093450` @ `0x140093450`):**
  Envía el código **IOCTL `0x9c402608`** con 12 bytes (`3 DWORDs`) de entrada sin buffer de salida.

> **Nota para nuestra app (`PCMonitor`):** En lugar de crear y firmar un driver de kernel propio desde cero, `PCMonitor` usa **LibreHardwareMonitorLib**, que encapsula el acceso seguro a sensores de CPU (incluido AMD Zen / Ryzen `TjMax` y `Tctl/Tdie`) y además añade soporte para GPUs dedicadas (AMD Radeon, NVIDIA, Intel).

---

## 3. Cómo mide el consumo de memoria RAM (`FUN_1400aac20` @ `0x1400aac20` y `FUN_140001ef0` @ `0x140001ef0`)

Core Temp no necesita un driver para medir la RAM. En `FUN_140001ef0` resuelve dinámicamente `GlobalMemoryStatusEx` mediante `GetProcAddress` sobre el módulo del sistema (`KERNEL32.dll`), con respaldo a `GlobalMemoryStatus` (`FUN_1400aac20`, pasando `dwLength = 0x38` si usa la estructura antigua).

En nuestra app usamos directamente `GlobalMemoryStatusEx` con `MEMORYSTATUSEX` (`dwLength = 64` bytes), obteniendo:
- `ullTotalPhys`: RAM física total
- `ullAvailPhys`: RAM física disponible
- `dwMemoryLoad`: porcentaje de uso reportado por Windows

---

## 4. Cómo oculta, muestra y actualiza los iconos en barra y bandeja

Core Temp separa dos conceptos distintos en Windows:

### A. Icono en la bandeja del sistema (*System Tray* / área de notificación)
Gestionado mediante `Shell_NotifyIconW` (`SHELL32.dll`) con las operaciones estándar `NOTIFYICONDATAW`:
- **Mostrar / añadir (`FUN_1400a9ca0` @ `0x1400a9ca0`):** Llama a `Shell_NotifyIconW(NIM_ADD = 0, ...)` con reintentos espaciados (`Sleep(500)` incremental) por si Explorer aún está inicializando la bandeja.
- **Actualizar (`FUN_1400aa050` @ `0x1400aa050`):** Actualiza el texto del tooltip (hasta `0x80` caracteres con `lstrcpynW`) y el icono mediante `Shell_NotifyIconW(NIM_MODIFY = 1, ...)`.
- **Ocultar / eliminar (`FUN_1400a9c00` @ `0x1400a9c00`):** Llama a `Shell_NotifyIconW(NIM_DELETE = 2, ...)` hasta 3 veces y libera los recursos GDI (`DestroyIcon`, `DeleteObject`).

### B. Renderizado dinámico de temperatura como icono (`FUN_1400aa680` @ `0x1400aa680`)
Para dibujar el número de temperatura en la bandeja:
1. Calcula el tamaño escalado por DPI (`MulDiv(16, dpi, 96)`).
2. Crea un bitmap compatible (`CreateBitmap`, `CreateCompatibleDC`) y pinta el fondo (`CreateBrushIndirect`, `FillRect`).
3. Dibuja el texto centrado (`SetTextColor`, `SetTextAlign`, `TextOutW`).
4. Convierte el bitmap en `HICON` usando `ImageList_Create`, `ImageList_AddMasked` e `ImageList_GetIcon`.
5. Libera los objetos GDI temporales (`DeleteDC`, `DeleteObject`, `ImageList_Destroy`).

### C. Ocultar/mostrar botón en la barra de tareas y ventana
Core Temp guarda las preferencias `HideTaskbarButton`, `CloseToSystray` y `Minimized` en `CoreTemp.ini` (`FUN_14009c6c0` @ `0x14009c6c0`) y controla la visibilidad de ventanas con `ShowWindow` (`FUN_14006e7a0` @ `0x14006e7a0`).

---

## 5. Otras funciones observadas en el binario

| Funcionalidad | Evidencia en `Core Temp.exe` |
| --- | --- |
| **Protección contra sobrecalentamiento** | Imports `POWRPROF.dll::SetSuspendState` y `USER32.dll::ExitWindowsEx` + sección `[Overheat protection settings]` |
| **Muestreo periódico** | `USER32.dll::SetTimer` gobernado por `ReadInt` (1000 ms por defecto) |
| **Auto-actualización / Red** | `WS2_32.dll` (Winsock) + `AutoUpdateCheck` |
| **Diagnóstico de fallos** | `dbghelp.dll` (`SymInitialize`, `StackWalk64`) |
| **Idiomas** | Carpeta `Languages\*.lng` y recurso PE `LANGUAGES` |
| **Soporte GPU** | Solo referencias a `iGPU` en paquetes de CPU; **no** monitorea GPUs dedicadas externas (como AMD Radeon RX o NVIDIA GeForce) |

Por esta última razón, `PCMonitor` añade lectura directa de **GPU dedicada** además de CPU y RAM.
