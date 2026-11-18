#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BINARY_SOURCE=""

if [[ -f "${SCRIPT_DIR}/PCMonitor" ]]; then
  BINARY_SOURCE="${SCRIPT_DIR}/PCMonitor"
elif [[ -f "${SCRIPT_DIR}/../publish-linux/PCMonitor" ]]; then
  BINARY_SOURCE="${SCRIPT_DIR}/../publish-linux/PCMonitor"
else
  echo "No se encontró el ejecutable PCMonitor junto al script ni en publish-linux/." >&2
  exit 1
fi

AUTOSTART_MODE="${1:-}"

echo "Instalando PC Monitor en /opt/pcmonitor y /usr/bin/pcmonitor..."
sudo mkdir -p /opt/pcmonitor /usr/share/applications
sudo cp "${BINARY_SOURCE}" /opt/pcmonitor/PCMonitor
sudo chmod 0755 /opt/pcmonitor/PCMonitor
sudo ln -sf /opt/pcmonitor/PCMonitor /usr/bin/pcmonitor

sudo tee /usr/share/applications/pcmonitor.desktop >/dev/null << 'EOF'
[Desktop Entry]
Type=Application
Version=1.0
Name=PC Monitor
Comment=Monitor de temperatura CPU, GPU y uso de memoria RAM
Exec=/usr/bin/pcmonitor
Icon=utilities-system-monitor
Terminal=false
Categories=System;Monitor;HardwareSettings;
StartupNotify=true
EOF

ENABLE_AUTOSTART="false"
if [[ "${AUTOSTART_MODE}" == "--autostart" ]]; then
  ENABLE_AUTOSTART="true"
elif [[ "${AUTOSTART_MODE}" == "--no-autostart" ]]; then
  ENABLE_AUTOSTART="false"
elif [[ -t 0 ]]; then
  read -r -p "¿Deseas que PC Monitor se inicie automáticamente al arrancar mostrando solo los iconos en la barra? [S/n]: " REPLY
  REPLY="${REPLY:-S}"
  if [[ "${REPLY}" =~ ^[SsYy]$ ]]; then
    ENABLE_AUTOSTART="true"
  fi
fi

AUTOSTART_DIR="${XDG_CONFIG_HOME:-$HOME/.config}/autostart"
AUTOSTART_FILE="${AUTOSTART_DIR}/pcmonitor.desktop"

if [[ "${ENABLE_AUTOSTART}" == "true" ]]; then
  mkdir -p "${AUTOSTART_DIR}"
  cat > "${AUTOSTART_FILE}" << 'EOF'
[Desktop Entry]
Type=Application
Version=1.0
Name=PC Monitor
Comment=Monitor de temperatura CPU, GPU y uso de memoria RAM
Exec=/usr/bin/pcmonitor --minimized
Icon=pcmonitor
Terminal=false
Categories=System;Monitor;HardwareSettings;
StartupNotify=false
X-GNOME-Autostart-enabled=true
EOF
  echo "Inicio automático activado (modo solo iconos en barra): ${AUTOSTART_FILE}"
else
  echo "Inicio automático no activado (puedes activarlo cuando quieras desde la ventana o el menú de PC Monitor)."
fi

echo "Instalación completada. Ejecuta 'pcmonitor' o ábrelo desde tu menú de aplicaciones."
