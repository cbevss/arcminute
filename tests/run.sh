#!/usr/bin/env bash
# Builds once, then runs the test classes side by side. Usage: tests/run.sh [Class ...]
cd "$(dirname "$0")/.." && dotnet build tests -c Release -v q --nologo 2>&1 | grep -E "error|warn" | sort -u | sed 's/\[[A-Z]:.*//' | head -20
c=("$@"); [ $# = 0 ] && c=(SensitivityTests SimTests ReplayStoreTests ExperimentTests ContentTests AudioEngineTests AudioDrillTests AudioDataTests AudioMoreTests); t=$(mktemp -d)
for x in "${c[@]}"; do (timeout 110 dotnet test tests -c Release --no-build --nologo --logger "console;verbosity=normal" --filter "FullyQualifiedName~$x" >"$t/$x" 2>&1; echo "exit $?" >>"$t/$x") & done; wait
for x in "${c[@]}"; do echo "== $x"; grep -E -A9 "^  Failed |error|^     (Passed|Failed):|Total tests" "$t/$x" | grep -vE "Test Run|Stack Trace|^\s*$|^--" | cut -c1-330 | tail -${LINES_MAX:-60}; done
