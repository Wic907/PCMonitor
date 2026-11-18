#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT_DIR="$(cd "${SCRIPT_DIR}/.." && pwd)"
PUBLISH_DIR="${1:-${ROOT_DIR}/publish-linux}"
VERSION="${2:-1.0.0}"
ARCH="amd64"
PKG_NAME="pcmonitor_${VERSION}_${ARCH}"
STAGE_DIR="${ROOT_DIR}/build-deb/${PKG_NAME}"

if [[ ! -f "${PUBLISH_DIR}/PCMonitor" ]]; then
  echo "Error: Binary not found at ${PUBLISH_DIR}/PCMonitor" >&2
  exit 1
fi

rm -rf "${STAGE_DIR}"
mkdir -p "${STAGE_DIR}/DEBIAN"
mkdir -p "${STAGE_DIR}/opt/pcmonitor"
mkdir -p "${STAGE_DIR}/usr/bin"
mkdir -p "${STAGE_DIR}/usr/share/applications"
mkdir -p "${STAGE_DIR}/usr/share/pixmaps"

cp "${PUBLISH_DIR}/PCMonitor" "${STAGE_DIR}/opt/pcmonitor/PCMonitor"
chmod 0755 "${STAGE_DIR}/opt/pcmonitor/PCMonitor"

ln -sf /opt/pcmonitor/PCMonitor "${STAGE_DIR}/usr/bin/pcmonitor"

cp "${ROOT_DIR}/src/PCMonitor/Assets/pc-monitor.ico" "${STAGE_DIR}/usr/share/pixmaps/pcmonitor.ico"
chmod 0644 "${STAGE_DIR}/usr/share/pixmaps/pcmonitor.ico"

cat > "${STAGE_DIR}/usr/share/applications/pcmonitor.desktop" << 'EOF'
[Desktop Entry]
Type=Application
Version=1.0
Name=PC Monitor
Comment=Monitor de temperatura CPU, GPU y uso de memoria RAM
Exec=/usr/bin/pcmonitor
Icon=/usr/share/pixmaps/pcmonitor.ico
Terminal=false
Categories=System;Monitor;HardwareSettings;
StartupNotify=true
EOF
chmod 0644 "${STAGE_DIR}/usr/share/applications/pcmonitor.desktop"

INSTALLED_SIZE=$(du -sk "${STAGE_DIR}/opt" "${STAGE_DIR}/usr" | awk '{sum += $1} END {print sum}')

cat > "${STAGE_DIR}/DEBIAN/control" << EOF
Package: pcmonitor
Version: ${VERSION}
Section: utils
Priority: optional
Architecture: ${ARCH}
Installed-Size: ${INSTALLED_SIZE}
Depends: libc6, libstdc++6, libx11-6, libice6, libsm6, libfontconfig1
Recommends: lm-sensors, gnome-shell-extension-appindicator | libayatana-appindicator3-1
Maintainer: Wic907 <https://github.com/Wic907/PCMonitor>
Description: Monitor ligero de temperatura CPU, GPU y memoria RAM para Linux
 Aplicacion de escritorio inspirada en Core Temp para Debian y Ubuntu.
 Muestra temperatura de CPU, GPU y consumo de memoria RAM con iconos
 dinamicos en la bandeja del sistema y opcion de inicio automatico.
EOF
chmod 0644 "${STAGE_DIR}/DEBIAN/control"
find "${STAGE_DIR}" -type d -exec chmod 0755 {} +

dpkg-deb --build --root-owner-group "${STAGE_DIR}" "${ROOT_DIR}/${PKG_NAME}.deb"
echo "Created package: ${ROOT_DIR}/${PKG_NAME}.deb"
