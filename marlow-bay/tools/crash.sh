#!/bin/sh
# Arrêt brutal pendant l'essai d'un niveau de graphismes : le jeu doit repartir avec un niveau plus léger. Usage : tools/crash.sh <dossier de sortie>
cd "$(dirname "$0")/.." || exit 1; export HOME="$1/homecrash"; rm -rf "$HOME"; mkdir -p "$HOME"
play() { timeout 60 godot --headless --path . --fixed-fps 60 -- --autotest --part=7 "$1" 2>&1 | grep -E "TUÉ|ok  |ECHEC|ERROR"; }
play --die=0; play --die=3; play --expect=0; play --die=1; play --expect=0
