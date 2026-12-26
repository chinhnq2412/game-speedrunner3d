#!/bin/bash
# Compiles the project and runs one compiled test assembly under the Editor's bundled Mono, without starting Unity.
# Usage: domain_tests.sh [filter] [assembly]
#   filter    part of a class name with its namespace; "" runs everything (default)
#   assembly  default SpeedRunner.Tests.Domain; lane B uses SpeedRunner.Tests.Floor with a filter for its pure classes
# A test that calls the engine (JsonUtility, AssetDatabase, GameObject ...) ends the runner with a Mono message; run it in Unity.
# The long crew tests play 1,000 seeded runs (about a minute); CREW_RUNS=100 in front of the command plays fewer.
# The Editor works out float formulas with 64 bits in between, a phone with 32. The script does it like the Editor; FLOATS=float32
# in front of the command does it like a phone. Rules must give the same answer both ways, so run both before a hand-over.
# Exit code: 0 when at least one test passed and none failed.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
project=$(cd "$here/.." && pwd)
root=$(cd "$project/../../AI-Game-Factory" && pwd)
filter=${1:-}
assembly=${2:-SpeedRunner.Tests.Domain}
export CREW_RUNS=${CREW_RUNS:-1000}
float=${FLOATS:--float32}
version=$(sed -n 's/^m_EditorVersion: //p' "$project/ProjectSettings/ProjectVersion.txt")
editor=${UNITY_EDITOR_APP:-/Applications/Unity/Hub/Editor/$version/Unity.app}
scripting="$editor/Contents/Resources/Scripting"
api="$scripting/UnityReferenceAssemblies/unity-4.8-api"

nunit=""
for candidate in "$root"/templates/GameBase3D/Library/PackageCache/com.unity.ext.nunit@*/net40/unity-custom/nunit.framework.dll; do
  if [ -f "$candidate" ]; then nunit=$candidate; fi
done
if [ -z "$nunit" ]; then
  echo "domain_tests.sh: nunit.framework.dll not found below templates/GameBase3D/Library"
  exit 2
fi

out=$(mktemp -d "${TMPDIR:-/tmp}/speedrunner-tests.XXXXXX")
trap 'rm -rf "$out"' EXIT
if ! UNITY_EDITOR_APP="$editor" "$here/compile.sh" "$out" > "$out/compile.txt" 2>&1; then
  cat "$out/compile.txt"
  echo "domain_tests.sh: the project does not compile"
  exit 1
fi
echo "game: $(grep '^assemblies ' "$out/compile.txt")"

mkdir "$out/runner"
"$scripting/NetCoreRuntime/dotnet" "$scripting/DotNetSdkRoslyn/csc.dll" -nologo -target:exe -nostdlib+ \
  -out:"$out/runner/MiniRunner.exe" -r:"$api/mscorlib.dll" -r:"$api/System.dll" -r:"$api/System.Core.dll" -r:"$nunit" "$here/MiniRunner.cs"
cp "$nunit" "$out/runner/"
"$scripting/MonoBleedingEdge/bin/mono" "-O=$float" "$out/runner/MiniRunner.exe" "$out/game/editor/$assembly.dll" "$filter" \
  "$out/game/editor" "$out/kit/editor" "$scripting/Managed/UnityEngine"
