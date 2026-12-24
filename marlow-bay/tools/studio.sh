#!/bin/sh
# Photos du jeu pour juger le rendu. Usage : tools/studio.sh <vues.txt> <dossier de sortie> [1280x720]. Format des vues : game/Studio.cs.
# Plusieurs fichiers de vues peuvent tourner en même temps ; s'arrête dès la première exception.
cd "$(dirname "$0")/.." || exit 1; V=$(realpath "$1"); mkdir -p "$2"; O=$(realpath "$2"); R=${3:-1280x720}; export HOME="$O/home$$"; L="$O/log$$.txt"; mkdir -p "$HOME"
timeout "${MAX:-110}" xvfb-run -a -s "-screen 0 ${R}x24" godot --path . --rendering-method gl_compatibility --rendering-driver opengl3 --audio-driver Dummy --resolution "$R" --fixed-fps 20 -- --studio="$V" > "$L" 2>&1 & P=$!
while kill -0 $P 2>/dev/null; do sleep 1; if grep -q 'Exception' "$L"; then sleep 1; kill $P; fi; done
cp "$HOME/.local/share/godot/app_userdata/Marlow Bay/shots/"*.png "$O/" 2>/dev/null; grep -E 'VUE|POIDS|ERROR|error|   at Marlow' "$L" | sort | uniq -c | sort -rn | cut -c1-260 | head -${LINES_MAX:-30}; rm -rf "$HOME"
