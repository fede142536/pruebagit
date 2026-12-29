#!/usr/bin/env bash
# Compila el núcleo (C# puro) y copia la DLL al proyecto Unity.
# Uso: Tools/build-core.sh        (requiere .NET SDK 8)
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
dest="$root/Game/Assets/Plugins/Core"

dotnet build "$root/Core/Core.csproj" -c Release --nologo -v quiet
mkdir -p "$dest"
cp "$root/Core/bin/Release/netstandard2.1/Football.Core.dll" "$dest/"
mkdir -p "$root/Game/Assets/Football/Resources"
cp "$root/Data/teams/argentina.json" "$root/Game/Assets/Football/Resources/teams.json"
cp "$root/Data/teams/continental.json" "$root/Game/Assets/Football/Resources/continental.json"
cp "$root/Data/teams/leagues.json" "$root/Game/Assets/Football/Resources/leagues.json"
cp "$root/Data/teams/stadiums.json" "$root/Game/Assets/Football/Resources/stadiums.json"
cp "$root/Data/balance/match.json" "$root/Game/Assets/Football/Resources/match.json"
cp "$root/Data/balance/match_indoor.json" "$root/Game/Assets/Football/Resources/match_indoor.json"
cp "$root/Data/locale/ui.es.json" "$root/Game/Assets/Football/Resources/ui_es.json"
for f in matchsim finance management career; do
  cp "$root/Data/balance/$f.json" "$root/Game/Assets/Football/Resources/$f.json"
done
cp "$root/Data/events.json" "$root/Game/Assets/Football/Resources/events.json"
cp "$root/Data/sponsors.json" "$root/Game/Assets/Football/Resources/sponsors.json"
cp "$root/Data/locale/news.es.json" "$root/Game/Assets/Football/Resources/news_es.json"
cp "$root/Data/locale/news.en.json" "$root/Game/Assets/Football/Resources/news_en.json"
cp "$root/Data/locale/ui.en.json" "$root/Game/Assets/Football/Resources/ui_en.json"
rm -f "$dest/Football.Core.xml"
echo "Núcleo copiado a: $dest (y equipos y balance a Game/Assets/Football/Resources/)"
