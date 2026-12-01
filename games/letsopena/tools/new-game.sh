#!/usr/bin/env bash
# Starts a new game in the Let's Open A... series (series task E16), from the café's skeleton:
#   games/letsopena/tools/new-game.sh <slug> "<Title>" <ClassPrefix>
#   e.g. games/letsopena/tools/new-game.sh restaurant "Let's Open A Restaurant!" Restaurant
# Makes games/letsopena/<slug> (project settings, packages with the engine, an empty scene, the UI theme,
# a build script, SimRunner and UnityCheck) and .github/workflows/<slug>-build.yml. The game's own code
# (Assets/Scripts) starts empty: copy what you need from the café and rename it.
set -euo pipefail
SLUG=${1:?slug}; TITLE=${2:?title}; PREFIX=${3:?class prefix}
HERE="$(cd "$(dirname "$0")" && pwd)"; SERIES="$(dirname "$HERE")"; REPO="$(cd "$SERIES/../.." && pwd)"
SRC="$SERIES/cafe"; DST="$SERIES/$SLUG"
[[ "$SLUG" =~ ^[a-z][a-z0-9-]*$ ]] || { echo "slug must be lowercase letters, numbers and dashes"; exit 1; }
[ -e "$DST" ] && { echo "$DST already exists"; exit 1; }
mkdir -p "$DST/Assets/Scripts/Sim" "$DST/Assets/Scripts/Game" "$DST/Assets/Editor" "$DST/Tools"
cp -r "$SRC/ProjectSettings" "$SRC/Packages" "$SRC/.gitignore" "$DST/"
cp -r "$SRC/Assets/Scenes" "$SRC/Assets/Resources" "$DST/Assets/"
cp "$SRC/Assets/link.xml" "$SRC"/Assets/*.meta "$DST/Assets/"
cp "$SRC/Assets/Scripts/Game.meta" "$SRC/Assets/Scripts/Sim.meta" "$DST/Assets/Scripts/"
mv "$DST/Assets/Resources/UI/Cafe.uss" "$DST/Assets/Resources/UI/$PREFIX.uss"
mv "$DST/Assets/Resources/UI/Cafe.uss.meta" "$DST/Assets/Resources/UI/$PREFIX.uss.meta"
python3 - "$DST" "$TITLE" "$PREFIX" <<'PY'
import sys, uuid, re, pathlib
dst, title, prefix = sys.argv[1], sys.argv[2], sys.argv[3]
p = pathlib.Path(dst, "ProjectSettings/ProjectSettings.asset"); s = p.read_text()
s = re.sub(r"productName: .*", "productName: " + title, s)
s = re.sub(r"productGUID: [0-9a-f]+", "productGUID: " + uuid.uuid4().hex, s)
p.write_text(s)
m = pathlib.Path(dst, f"Assets/Resources/UI/{prefix}.uss.meta"); m.write_text(re.sub(r"guid: [0-9a-f]+", "guid: " + uuid.uuid4().hex, m.read_text()))
PY
sed -e "s/CafeBuild/${PREFIX}Build/g" -e "s#site/games/cafe#site/games/$SLUG#g" -e "s#games/letsopena/cafe#games/letsopena/$SLUG#g" \
    -e "s/Let's Open A Café!/$TITLE/g" -e "s/\"Cafe\//\"$PREFIX\//g" -e "s/is \"cafe\"/is \"$SLUG\"/" \
    -e "s/BuildWebGL(\"cafe\"/BuildWebGL(\"$SLUG\"/" "$SRC/Assets/Editor/CafeBuild.cs" > "$DST/Assets/Editor/${PREFIX}Build.cs"
cp -r "$SRC/Tools/UnityCheck" "$DST/Tools/"; rm -rf "$DST"/Tools/*/bin "$DST"/Tools/*/obj
mkdir -p "$DST/Tools/SimRunner"
cp "$SRC/Tools/SimRunner/SimRunner.csproj" "$DST/Tools/SimRunner/"
cat > "$DST/Tools/SimRunner/Program.cs" <<CS
using System;
// Headless checks for $TITLE: dotnet run -c Release -- test
static class Program
{
    static int Main(string[] args) { Console.WriteLine("0 passed, 0 failed (no tests yet)"); return 0; }
}
CS
cat > "$DST/README.md" <<MD
# $TITLE

A game in the Let's Open A... series (\`../SERIES_DESIGN.md\`), on the shared engine in \`../engine\`.
Started from the café's skeleton with \`../tools/new-game.sh\`.
MD
sed -e "s/Café WebGL build/$TITLE WebGL build/" -e "s#games/letsopena/cafe#games/letsopena/$SLUG#g" -e "s/cafe-build/$SLUG-build/g" \
    -e "s/game: cafe/game: $SLUG/" -e "s/slug: cafe/slug: $SLUG/" -e "s/method: CafeBuild.BuildWebGL/method: ${PREFIX}Build.BuildWebGL/" \
    -e "s/title: \"Let's Open A Café!\"/title: \"$TITLE\"/" -e "3s/.*/# $TITLE (games\/letsopena\/$SLUG). Rebuilds when the game or the shared engine changes./" \
    "$REPO/.github/workflows/cafe-build.yml" > "$REPO/.github/workflows/$SLUG-build.yml"
echo "Made $DST and .github/workflows/$SLUG-build.yml."
echo "Next: write Assets/Scripts (pack, sim, view, HUD, runner), fix the description in the workflow, add tests."
