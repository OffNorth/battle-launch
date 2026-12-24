#!/bin/sh
# Fabrique l'APK signé. Clé attendue hors du dépôt : ~/.android/marlowbay-release.keystore et ~/.android/marlowbay.pass
cd "$(dirname "$0")/.." || exit 1; mkdir -p build; touch build/.gdignore
export GODOT_ANDROID_KEYSTORE_RELEASE_PATH="$HOME/.android/marlowbay-release.keystore" GODOT_ANDROID_KEYSTORE_RELEASE_USER=marlowbay
GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD=$(cat "$HOME/.android/marlowbay.pass") || exit 1; export GODOT_ANDROID_KEYSTORE_RELEASE_PASSWORD
godot --headless --path . --export-release "${1:-Android}" "${2:-build/MarlowBay.apk}"
