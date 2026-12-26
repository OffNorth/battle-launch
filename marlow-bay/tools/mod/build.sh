#!/bin/sh
# Fabrique MarlowMod.zip. Usage : tools/mod/build.sh <dossier avec MarlowBay.dll et GodotSharp.dll de la version visée>
cd "$(dirname "$0")" || exit 1; [ -f "$1/MarlowBay.dll" ] || { echo "Usage : build.sh <dossier des dll du jeu>"; exit 1; }; rm -rf out MarlowMod.zip
dotnet build Hook -c Release -o out/hook > /dev/null && dotnet build Menu -c Release -o out/menu -p:GameDir="$(cd "$1" && pwd)" > /dev/null || exit 1
mkdir -p out/MarlowMod && cp out/hook/MarlowMod.Hook.dll out/menu/MarlowMod.Menu.dll mod.ps1 MarlowMod.bat out/MarlowMod/ && (cd out && zip -qr9 ../MarlowMod.zip MarlowMod) && ls -l MarlowMod.zip
