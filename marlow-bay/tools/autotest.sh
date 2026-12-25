#!/bin/sh
# Joue le jeu tout seul, en 11 parties parallèles. Usage : tools/autotest.sh <dossier de sortie> [render]
# PARTS="2 4" ne joue que ces parties ; LIMIT=900 leur laisse 900 s (le dessin sans carte graphique est lent).
cd "$(dirname "$0")/.." || exit 1; OUT=$1; MODE=$2; for p in ${PARTS:-1 2 3 4 5 6 7 8 9 0 n d r l v}; do rm -f "$OUT/part$p.log"; done
for p in ${PARTS:-1 2 3 4 5 6 7 8 9 0 n d r l v}; do (
  export HOME="$OUT/home$p"; rm -rf "$HOME"; mkdir -p "$HOME"
  if [ "$MODE" = render ]; then timeout ${LIMIT:-400} xvfb-run -a -s "-screen 0 1280x720x24" godot --path . --rendering-method gl_compatibility --rendering-driver opengl3 --audio-driver Dummy --resolution 1280x720 --fixed-fps 15 -- --autotest --part=$p
  else timeout ${LIMIT:-400} godot --headless --path . --fixed-fps 60 -- --autotest --part=$p; fi > "$OUT/part$p.log" 2>&1
) & done; wait
cat $(for p in ${PARTS:-1 2 3 4 5 6 7 8 9 0 n d r l v}; do echo "$OUT/part$p.log"; done) > "$OUT/all.txt"; grep -hE 'ok  |ECHEC|ERROR|AUTOTEST|   at Marlow' "$OUT/all.txt" | grep -v 'Leaked unsafe'
! grep -qE 'ECHEC|^ERROR' "$OUT/all.txt"
