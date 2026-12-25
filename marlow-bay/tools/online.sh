#!/bin/sh
# Deux jeux complets jouent ensemble sur cette machine, en temps réel. Usage : tools/online.sh <dossier de sortie> [wifi|net]
# wifi : l'un héberge, l'autre le rejoint. net : tous deux passent par le serveur de server/ (construit ici).
cd "$(dirname "$0")/.." || exit 1; OUT=$1; MODE=${2:-wifi}; D="$OUT/$MODE"; rm -rf "$D"; mkdir -p "$D/h" "$D/g"; EXTRA=--wifi; SRV=
if [ "$MODE" = net ]; then dotnet publish server/Server.csproj -c Release -o "$D/srv" > "$D/srv.log" 2>&1 || exit 1; PORT=47855 dotnet "$D/srv/MarlowServer.dll" >> "$D/srv.log" 2>&1 & SRV=$!; EXTRA=--server=ws://127.0.0.1:47855; sleep 2; fi
for r in h g; do HOME="$D/$r" timeout ${LIMIT:-170} godot --headless --path . -- --autotest --part=$r --share="$D/code" $EXTRA > "$D/$r.log" 2>&1 & done
i=0; while [ $i -lt ${LIMIT:-170} ] && [ $(grep -l AUTOTEST "$D/h.log" "$D/g.log" 2>/dev/null | wc -l) -lt 2 ]; do sleep 1; i=$((i+1)); done; [ -n "$SRV" ] && kill $SRV
sleep 1; grep -hE 'ok  |ECHEC|ERROR|AUTOTEST' "$D/h.log" "$D/g.log" | grep -v 'Leaked unsafe'; ! grep -qE 'ECHEC|^ERROR' "$D/h.log" "$D/g.log"
