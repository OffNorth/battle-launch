#!/bin/sh
# Récupère les fichiers lourds déposés par le propriétaire dans la publication GitHub « depot » (préversion : ni le site ni le launcher ne la voient).
#   tools/depot.sh <dossier de sortie> [étiquette]      un dossier neuf par fichier ; rien n'est ouvert ni exécuté ici.
set -eu
out="$1"; tag="${2:-depot}"; repo=OffNorth/battle-launch; mkdir -p "$out"
gh api "repos/$repo/releases/tags/$tag" --jq '.assets[] | [.name, .size, .browser_download_url] | @tsv' | while IFS="$(printf '\t')" read -r name size url; do
    d="$out/${name%.*}"; f="$d/$name"; [ -f "$f" ] && [ "$(stat -c %s "$f")" = "$size" ] && { echo "déjà là  $name"; continue; }
    mkdir -p "$d"; curl -fsSL --retry 3 -o "$f" "$url"; [ "$(stat -c %s "$f")" = "$size" ] || { echo "INCOMPLET $name"; exit 1; }; echo "reçu     $name  $((size / 1048576)) Mo"
done
