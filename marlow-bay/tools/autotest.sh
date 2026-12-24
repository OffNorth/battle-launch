#!/bin/sh
# Joue le jeu tout seul, en 5 parties parallèles. Usage : tools/autotest.sh <dossier de sortie> [render]
cd "$(dirname "$0")/.." || exit 1; OUT=$1; MODE=$2; rm -f "$OUT"/part?.log
for p in ${PARTS:-1 2 3 4 5}; do (
  export HOME="$OUT/home$p"; rm -rf "$HOME"; mkdir -p "$HOME"
  if [ "$MODE" = render ]; then timeout 240 xvfb-run -a -s "-screen 0 1280x720x24" godot --path . --rendering-method gl_compatibility --rendering-driver opengl3 --audio-driver Dummy --resolution 1280x720 --fixed-fps 15 -- --autotest --part=$p
  else timeout 240 godot --headless --path . --fixed-fps 60 -- --autotest --part=$p; fi > "$OUT/part$p.log" 2>&1
) & done; wait
grep -hE 'ok  |ECHEC|ERROR|AUTOTEST|   at Marlow' "$OUT"/part?.log
! grep -qE 'ECHEC|^ERROR' "$OUT"/part?.log
