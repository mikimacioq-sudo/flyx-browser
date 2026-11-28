#!/usr/bin/env bash
# Flyx Browser — Linux Installation Script
set -e

echo "⚡ [Flyx Browser] Rozpoczynanie instalacji na systemie Linux..."

# 1. Detect Package Manager and install dependencies
if command -v apt-get &> /dev/null; then
    echo "📦 Wykryto system oparty na Debianie/Ubuntu. Instalowanie zależności..."
    sudo apt-get update -qq
    sudo apt-get install -y python3 python3-gi python3-gi-cairo gir1.2-gtk-3.0 gir1.2-webkit2-4.1 || sudo apt-get install -y gir1.2-webkit2-4.0
elif command -v dnf &> /dev/null; then
    echo "📦 Wykryto system Fedora/RHEL. Instalowanie zależności..."
    sudo dnf install -y python3-gobject gtk3 webkit2gtk4.1
elif command -v pacman &> /dev/null; then
    echo "📦 Wykryto system Arch Linux. Instalowanie zależności..."
    sudo pacman -Sy --noconfirm python-gobject gtk3 webkit2gtk-4.1
else
    echo "⚠️ Nie rozpoznano menedżera pakietów. Upewnij się, że masz zainstalowane: python3, python3-gi, gtk3, webkit2gtk."
fi

# 2. Install executable to /usr/local/bin
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PARENT_DIR="$(dirname "$SCRIPT_DIR")"

echo "🚀 Kopiowanie pliku wykonywalnego do /usr/local/bin/flyx-browser..."
sudo cp "$SCRIPT_DIR/flyx_browser.py" /usr/local/bin/flyx-browser
sudo chmod +x /usr/local/bin/flyx-browser

# 3. Install Icon
echo "🎨 Instalowanie ikony Flyx Browser..."
sudo mkdir -p /usr/local/share/icons/hicolor/256x256/apps
if [ -f "$PARENT_DIR/Assets/logo.png" ]; then
    sudo cp "$PARENT_DIR/Assets/logo.png" /usr/local/share/icons/hicolor/256x256/apps/flyx-browser.png
fi

# 4. Install Desktop file
echo "🖥️ Instalowanie skrótu aplikacji w menu systemowym..."
sudo cp "$SCRIPT_DIR/flyx-browser.desktop" /usr/local/share/applications/flyx-browser.desktop
if command -v update-desktop-database &> /dev/null; then
    sudo update-desktop-database
fi

echo "✅ [Flyx Browser] Instalacja zakończona sukcesem!"
echo "👉 Możesz teraz uruchomić przeglądarkę wpisując w terminalu: flyx-browser"
echo "👉 Lub wyszukując 'Flyx Browser' w menu aplikacji Twojego środowiska (GNOME/KDE/XFCE)."
