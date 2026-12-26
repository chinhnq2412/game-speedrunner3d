#!/bin/bash
# Compiles all assemblies of Speed Runner with the Editor's own compiler, without starting Unity.
# Usage: compile.sh [output folder]
# Without a folder the output goes to a new temporary folder that is removed at the end, so several lanes can run it at once.
# Exit code: 0 clean, 1 compile or convention errors, 2 the tool could not run. Shaders, imports and scenes are not checked.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
project=$(cd "$here/.." && pwd)
root=$(cd "$project/../../AI-Game-Factory" && pwd)
version=$(sed -n 's/^m_EditorVersion: //p' "$project/ProjectSettings/ProjectVersion.txt")
editor=${UNITY_EDITOR_APP:-/Applications/Unity/Hub/Editor/$version/Unity.app}
tool="$root/tools/gamekit_compile_check.py"

own=""
if [ $# -ge 1 ]; then
  mkdir -p "$1"
  out=$(cd "$1" && pwd)
else
  out=$(mktemp -d "${TMPDIR:-/tmp}/speedrunner-compile.XXXXXX")
  own=$out
fi
trap 'if [ -n "$own" ]; then rm -rf "$own"; fi' EXIT

# Step 1: the kit. Its assemblies become a donor, laid out like the Library folder of a Unity project.
if ! python3 -I -B "$tool" --package "$root/packages/com.gamefactory.gamekit" --unity "$editor" --quiet-warnings --out "$out/kit" > "$out/kit.txt" 2>&1; then
  cat "$out/kit.txt"
  echo "compile.sh: the kit does not compile"
  exit 2
fi
echo "kit: $(grep '^assemblies ' "$out/kit.txt")"
mkdir -p "$out/donor/Library/ScriptAssemblies" "$out/donor/Library/Bee/PlayerScriptAssemblies"
cp "$out"/kit/editor/*.dll "$out/donor/Library/ScriptAssemblies/"
cp "$out"/kit/player/*.dll "$out/donor/Library/Bee/PlayerScriptAssemblies/"

# Step 2: the game.
python3 -I -B "$tool" --package "$project/Assets/Game" --unity "$editor" \
  --donor "$out/donor" --donor "$root/templates/GameBase3D" --out "$out/game"
