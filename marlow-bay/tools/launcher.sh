#!/bin/sh
# Fabrique le launcher Windows (build/MarlowBay-Launcher.exe) et joue ses essais. Demande Mono (mcs, mono) ; le programme tourne avec le .NET Framework 4 déjà présent dans Windows 10 et 11.
cd "$(dirname "$0")/.." || exit 1; mkdir -p build; touch build/.gdignore launcher/.gdignore; R="-r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Web.Extensions.dll"
mcs -langversion:7 -out:build/launcher-test.exe launcher/Core.cs launcher/Test.cs $R && LC_ALL=C.UTF-8 mono build/launcher-test.exe || exit 1; rm -f build/launcher-test.exe
mcs -langversion:7 -optimize+ -target:winexe -platform:anycpu -win32icon:launcher/icon.ico -resource:launcher/col.jpg,col.jpg -resource:launcher/ville.jpg,ville.jpg -resource:launcher/vol.jpg,vol.jpg -out:build/MarlowBay-Launcher.exe launcher/Core.cs launcher/Ui.cs launcher/Window.cs $R -r:System.Windows.Forms.dll -r:System.Drawing.dll && ls -l build/MarlowBay-Launcher.exe
