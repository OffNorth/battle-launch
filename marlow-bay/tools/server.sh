#!/bin/sh
# Serveur Windows à double-cliquer (il contient tout, rien à installer) : build/MarlowBay-Server.zip
cd "$(dirname "$0")/.." || exit 1; O=build/server; mkdir -p build "$O"; touch build/.gdignore; rm -f "$O"/*.exe "$O"/*.txt build/MarlowBay-Server.zip
dotnet publish server/Server.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o build/server.tmp || exit 1
cp build/server.tmp/MarlowServer.exe "$O/MarlowBay-Server.exe" && sed 's/$/\r/' server/LISEZ-MOI.txt > "$O/LISEZ-MOI.txt" && cd "$O" && python3 -c "
import zipfile
with zipfile.ZipFile('../MarlowBay-Server.zip','w',zipfile.ZIP_DEFLATED) as z:
    for f in ('MarlowBay-Server.exe','LISEZ-MOI.txt'): z.write(f,'MarlowBay-Server/'+f)
" && ls -l ../MarlowBay-Server.zip
