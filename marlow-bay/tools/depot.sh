#!/bin/sh
# Récupère les fichiers lourds déposés par le propriétaire dans la publication GitHub « Depot », même encore en brouillon
# (ni le site ni le launcher ne la voient).
#   tools/depot.sh <dossier de sortie> [étiquette]      un dossier neuf par fichier ; rien n'est ouvert ni exécuté ici.
set -eu
out="$1"; tag="${2:-depot}"; repo=repos/OffNorth/battle-launch/releases; mkdir -p "$out"
gh api "$repo?per_page=50" --jq ".[] | select(.tag_name == \"$tag\") | .assets[] | [.id, .size, .name] | @tsv" | while IFS="$(printf '\t')" read -r id size name; do
    d="$out/${name%.*}"; f="$d/$name"; [ -f "$f" ] && [ "$(stat -c %s "$f")" = "$size" ] && { echo "déjà là  $name"; continue; }
    mkdir -p "$d"; gh api -H 'Accept: application/octet-stream' "$repo/assets/$id" > "$f" < /dev/null; [ "$(stat -c %s "$f")" = "$size" ] || { echo "INCOMPLET $name"; exit 1; }; echo "reçu     $name  $((size / 1048576)) Mo"
done
