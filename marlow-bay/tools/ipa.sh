#!/bin/sh
# Fabrique l'IPA non signé, sur un Mac uniquement (Xcode, .NET 8, Godot 4.5 .NET et ses modèles d'export).
# GODOT=chemin de Godot. L'IPA doit ensuite être signé (Sideloadly, AltStore ou Xcode) pour s'installer sur un iPhone.
set -e; cd "$(dirname "$0")/.."; [ "$(uname)" = Darwin ] || { echo "Un Mac est nécessaire."; exit 1; }
mkdir -p build; touch build/.gdignore; rm -rf build/ios; mkdir -p build/ios; GODOT=${GODOT:-godot}
"$GODOT" --headless --path . --import || true # le premier import peut rendre un code d'erreur sans gravité
"$GODOT" --headless --path . --export-release iOS build/ios/MarlowBay.ipa
xcodebuild -project build/ios/MarlowBay.xcodeproj -scheme MarlowBay -configuration Release -sdk iphoneos -destination generic/platform=iOS -derivedDataPath build/ios/dd CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY= build
APP=$(find build/ios/dd/Build/Products -maxdepth 2 -name '*.app' | head -1); [ -d "$APP" ]
rm -rf build/ios/Payload build/MarlowBay.ipa; mkdir build/ios/Payload; cp -R "$APP" build/ios/Payload/; (cd build/ios && zip -qry ../MarlowBay.ipa Payload); ls -l build/MarlowBay.ipa
