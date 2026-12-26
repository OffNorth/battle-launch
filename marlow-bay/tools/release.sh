#!/bin/sh
# Prépare les fichiers à publier dans build/release : noms fixes attendus par le site et le launcher, et la fiche version.json (taille, empreinte). Ne met rien en ligne.
# Usage : tools/release.sh 0.14.0   (après apk.sh, pc.sh, server.sh, launcher.sh, et l'IPA copiée dans build/MarlowBay.ipa)
V=$1; [ -n "$V" ] || { echo "version ?"; exit 1; }; cd "$(dirname "$0")/.." || exit 1; mkdir -p build/release; grep -q "config/version=\"$V\"" project.godot || { echo "project.godot n'est pas en $V"; exit 1; }
for f in MarlowBay.apk MarlowBay.ipa MarlowBay-PC.zip MarlowBay-Server.zip MarlowBay-Launcher.zip; do [ -s "build/$f" ] || { echo "manque build/$f"; exit 1; }; cp "build/$f" build/release/; done
python3 - "$V" <<'P'
import hashlib, json, sys, zipfile
p = 'build/release/MarlowBay-PC.zip'; h = hashlib.sha256(); z = zipfile.ZipFile(p); assert 'MarlowBay-PC/MarlowBay.exe' in z.namelist()
with open(p, 'rb') as f:
    for b in iter(lambda: f.read(1 << 20), b''): h.update(b)
v = sys.argv[1]; json.dump({'version': v, 'pc': {'url': 'https://github.com/OffNorth/battle-launch/releases/latest/download/MarlowBay-PC.zip', 'size': __import__('os').path.getsize(p), 'sha256': h.hexdigest(), 'unpacked': sum(i.file_size for i in z.infolist())}, **json.load(open('launcher/notes.json', encoding='utf-8'))}, open('build/release/version.json', 'w'), indent=1)
P
ls -l build/release
