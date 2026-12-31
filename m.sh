#!/usr/bin/env bash
# Writes the training maps again and checks their geometry. Usage: ./m.sh [map id] [-v]
set -e; cd "$(dirname "$0")"; for f in tools/author/maps_*.py; do python "$f"; done
dotnet build cli -c Release -v q --nologo 2>&1 | grep -E "error|warn" | sort -u || true
if [ -n "$1" ] && [ "$1" != "-v" ]; then dotnet cli/bin/Release/net8.0/arcminute-tool.dll maps --map "$1" -v; else dotnet cli/bin/Release/net8.0/arcminute-tool.dll maps "$@"; fi
