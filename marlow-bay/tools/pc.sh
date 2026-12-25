#!/bin/sh
# Fabrique la version Windows 64 bits : un dossier à dézipper, puis MarlowBay.exe. Demande le modèle windows_release_x86_64.exe de Godot 4.5 .NET.
cd "$(dirname "$0")/.." || exit 1; rm -rf build/pc; mkdir -p build/pc; touch build/.gdignore
godot --headless --path . --export-release Windows build/pc/MarlowBay.exe || exit 1; [ -f build/pc/MarlowBay.pck ] && ls build/pc/data_* > /dev/null || exit 1
cd build && rm -f MarlowBay-PC.zip && mv pc MarlowBay-PC && zip -qr9 MarlowBay-PC.zip MarlowBay-PC && mv MarlowBay-PC pc && ls -l MarlowBay-PC.zip
