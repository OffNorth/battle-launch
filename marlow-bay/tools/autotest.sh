#!/bin/sh
# Joue le jeu tout seul, en 54 parties parallèles. Usage : tools/autotest.sh <dossier de sortie> [render]
# EXTRA="--quality=3 --only=14,15" : niveau de graphismes, lieux de la partie 4.
# PARTS="2 4" ne joue que ces parties ; LIMIT=900 leur laisse 900 s (le dessin sans carte graphique est lent).
cd "$(dirname "$0")/.." || exit 1; OUT=$1; MODE=$2; for p in ${PARTS:-1 2 3 4 5 6 7 8 9 0 n d r l v q m c p j t i b k o e w x y z a s u f A G C B D E F H I J K L M N O P Q R S T}; do rm -f "$OUT/part$p.log"; done
# L'allocateur de Linux garde la mémoire rendue par les fils de chargement ; Android, iOS et Windows ont le leur. Réglé serré, il laisse voir une vraie fuite (partie 7, --leak=1).
export MALLOC_ARENA_MAX=1 MALLOC_MMAP_THRESHOLD_=65536 MALLOC_TRIM_THRESHOLD_=65536
for p in ${PARTS:-1 2 3 4 5 6 7 8 9 0 n d r l v q m c p j t i b k o e w x y z a s u f A G C B D E F H I J K L M N O P Q R S T}; do (
  export HOME="$OUT/home$p"; rm -rf "$HOME"; mkdir -p "$HOME"
  if [ "$MODE" = render ]; then timeout ${LIMIT:-400} xvfb-run -a -s "-screen 0 ${SIZE:-1280x720}x24" godot --path . --rendering-method gl_compatibility --rendering-driver opengl3 --audio-driver Dummy --resolution ${SIZE:-1280x720} --fixed-fps ${FPS:-15} -- --autotest --part=$p $([ $p = w ] && echo --pc) $EXTRA
  else timeout ${LIMIT:-400} godot --headless --path . --fixed-fps 60 -- --autotest --part=$p $([ $p = w ] && echo --pc) $EXTRA; fi > "$OUT/part$p.log" 2>&1
) & done; wait
cat $(for p in ${PARTS:-1 2 3 4 5 6 7 8 9 0 n d r l v q m c p j t i b k o e w x y z a s u f A G C B D E F H I J K L M N O P Q R S T}; do echo "$OUT/part$p.log"; done) > "$OUT/all.txt"; grep -hE 'ok  |ECHEC|ERROR|AUTOTEST|   at Marlow' "$OUT/all.txt" | grep -v 'Leaked unsafe'
! grep -qE 'ECHEC|^ERROR' "$OUT/all.txt"
