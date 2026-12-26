#!/bin/sh
# Version Windows personnelle, avec le menu de mod (mod/). À ne pas publier : les versions normales (tools/pc.sh) ne le contiennent pas.
cd "$(dirname "$0")/.." || exit 1; rm -rf build/mod; mkdir -p build/mod/MarlowBay-Mod; touch build/.gdignore
ModMenu=true godot --headless --path . --export-release Windows build/mod/MarlowBay-Mod/MarlowBay.exe || exit 1; [ -f build/mod/MarlowBay-Mod/MarlowBay.pck ] && ls build/mod/MarlowBay-Mod/data_* > /dev/null || exit 1
cd build/mod && zip -qr9 MarlowBay-Mod.zip MarlowBay-Mod && ls -l MarlowBay-Mod.zip
