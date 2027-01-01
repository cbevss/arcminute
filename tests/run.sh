#!/usr/bin/env bash
# Builds once, then runs the test classes side by side. Usage: tests/run.sh [Class ...]
cd "$(dirname "$0")/.." || exit 1; b=$(dotnet build tests -c Release -v q --nologo 2>&1); ok=$?; grep -E "error|warn" <<<"$b" | sort -u | sed 's/\[[A-Z]:.*//' | head -20; [ $ok = 0 ] || { echo "BUILD FAILED, nothing was tested"; exit 1; }
c=("$@"); [ $# = 0 ] && c=(SensitivityTests SimTests ReplayStoreTests ExperimentTests ContentTests AudioEngineTests AudioDrillTests AudioDataTests AudioMoreTests MapTests MapSoundTests ImportTests LearnTests FriendTests UpdateTests OpenAccessTests GunTests SixthTests LiveTests SiegeTests); t=$(mktemp -d)
for x in "${c[@]}"; do (timeout 110 dotnet test tests -c Release --no-build --nologo --logger "console;verbosity=normal" --filter "FullyQualifiedName~$x" >"$t/$x" 2>&1; echo "exit $?" >>"$t/$x") & done; wait
for x in "${c[@]}"; do echo "== $x"; grep -E -A9 "^  Failed |error|^     (Passed|Failed):|Total tests" "$t/$x" | grep -vE "Test Run|Stack Trace|^\s*$|^--" | cut -c1-330 | tail -${LINES_MAX:-60}; done
