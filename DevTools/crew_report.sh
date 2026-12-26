#!/bin/bash
# Plays the game without Unity and writes DevTools/reports/crew_report.md: motor table, 20 watched runs, seeded runs, conditions.
# Usage: crew_report.sh [runs]     runs: number of seeded runs, default 1000
# Exit code: 0 when the report was written. It judges nothing: domain_tests.sh does.
set -euo pipefail
here=$(cd "$(dirname "$0")" && pwd)
project=$(cd "$here/.." && pwd)
runs=${1:-1000}
version=$(sed -n 's/^m_EditorVersion: //p' "$project/ProjectSettings/ProjectVersion.txt")
editor=${UNITY_EDITOR_APP:-/Applications/Unity/Hub/Editor/$version/Unity.app}
scripting="$editor/Contents/Resources/Scripting"
api="$scripting/UnityReferenceAssemblies/unity-4.8-api"

out=$(mktemp -d "${TMPDIR:-/tmp}/speedrunner-report.XXXXXX")
trap 'rm -rf "$out"' EXIT
if ! UNITY_EDITOR_APP="$editor" "$here/compile.sh" "$out" > "$out/compile.txt" 2>&1; then
  cat "$out/compile.txt"
  echo "crew_report.sh: the project does not compile"
  exit 1
fi

bin="$out/bin"
mkdir "$bin"
cp "$out/kit/editor/GameFactory.GameKit.Domain.dll" "$out/game/editor/SpeedRunner.Contracts.dll" "$out/game/editor/SpeedRunner.Domain.dll" \
  "$out/game/editor/SpeedRunner.Tests.Shared.dll" "$out/game/editor/SpeedRunner.Tests.Domain.dll" "$bin/"
"$scripting/NetCoreRuntime/dotnet" "$scripting/DotNetSdkRoslyn/csc.dll" -nologo -langversion:9 -optimize+ -target:exe -nostdlib+ \
  -out:"$bin/CrewReport.exe" -r:"$api/mscorlib.dll" -r:"$api/System.dll" -r:"$api/System.Core.dll" -r:"$api/Facades/netstandard.dll" \
  -r:"$bin/GameFactory.GameKit.Domain.dll" -r:"$bin/SpeedRunner.Contracts.dll" -r:"$bin/SpeedRunner.Domain.dll" \
  -r:"$bin/SpeedRunner.Tests.Shared.dll" -r:"$bin/SpeedRunner.Tests.Domain.dll" "$here/CrewReport.cs"

mkdir -p "$here/reports"
"$scripting/MonoBleedingEdge/bin/mono" "$bin/CrewReport.exe" "$here/reports/crew_report.md" "$runs"
echo "crew report: $here/reports/crew_report.md"
