#!/usr/bin/env bash
# Prepara una versión nueva: pasa las pruebas, compila Click.exe y escribe version.txt.
# Antes hay que subir <Version> en src/Click/Click.csproj. Después, commit y push a la rama
# principal: los programas instalados la detectan solos.
set -euo pipefail
cd "$(dirname "$0")"

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/Click/Click.csproj)
dotnet test tests/Click.Tests
dotnet build src/Click -c Release -f net48 --no-incremental
cp src/Click/bin/Release/net48/Click.exe Click.exe
printf '%s\n%s\n' "$version" "$(sha256sum Click.exe | cut -d' ' -f1)" > version.txt
echo "Listo: Click $version"
