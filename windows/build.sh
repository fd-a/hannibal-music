#!/bin/bash
# Builds the Windows version (x64, self-contained single .exe + player files) into ../build and zips it.
# Works on macOS, Linux or Windows (Git Bash) with the .NET 8 SDK.
set -euo pipefail
cd "$(dirname "$0")/.."
DOTNET="${DOTNET:-$(command -v dotnet || echo "$HOME/.dotnet/dotnet")}"
rm -rf "build/windows/${RID:-win-x64}"
"$DOTNET" publish windows/HannibalMusic.csproj -c Release -r "${RID:-win-x64}" --self-contained true \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "build/windows/${RID:-win-x64}/Hannibal Music"
(cd "build/windows/${RID:-win-x64}" && rm -f "Hannibal Music"/*.pdb && zip -qr "../../Hannibal-Music-Windows-${RID:-win-x64}-beta.zip" "Hannibal Music")
echo "Built build/Hannibal-Music-Windows-${RID:-win-x64}-beta.zip"
