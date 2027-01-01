#!/usr/bin/env bash
# Builds everything a release needs into dist: the installer, the portable zip and their checksums.
# Needs Godot in .toolchain/godot, its export template (see below), Python 3 and the C# compiler that is part of Windows.
set -e; cd "$(dirname "$0")/.."; G=".toolchain/godot/Godot_v4.7.2-stable_mono_win64/Godot_v4.7.2-stable_mono_win64_console.exe"; T=.toolchain/templates/windows_release_x86_64.exe; O=dist/Arcminute
V=$(sed -nE 's/.*string Version = "([0-9]+\.[0-9]+\.[0-9]+)".*/\1/p' core/Brand.cs); [ -n "$V" ] || { echo "No version in core/Brand.cs"; exit 1; }
# Without these two, a compiler helper stays alive and the export waits ten minutes for it.
export UseSharedCompilation=false MSBUILDDISABLENODEREUSE=1
[ -f "$T" ] || { echo "Missing $T. It is inside Godot_v4.7.2-stable_mono_export_templates.tpz from the Godot 4.7.2 release page."; exit 1; }
rm -rf dist; mkdir -p "$O"
"$G" --headless --path game --export-release Windows "$(cygpath -w "$PWD/$O/Arcminute.exe")" > dist/export.log 2>&1 || { tail -20 dist/export.log; exit 1; }
[ -f "$O/Arcminute.exe" ] && ls "$O"/data_*/Arcminute.dll > /dev/null || { echo "Export failed"; tail -20 dist/export.log; exit 1; }
cp NOTICES.md LICENSE "$O/"; cp docs/GUIDE.md "$O/Player guide.md"; mkdir -p "$O/docs"; cp docs/{SCORING,SIXTH_SENSE,SIEGE_COVERAGE,ALGORITHM,STUDY,INPUT,COVERAGE,AUDIO_TRAINING,AUDIO_BENCHMARKS,AUDIO_ASSETS,MAP_TRAINING,MAP_EDITOR,MAP_FORMAT,SIEGE_ACADEMY,STRATEGY_SOURCES,PERFORMANCE}.md "$O/docs/"
# Development steps must not be in the release assembly.
if python tools/has_dev_code.py "$O"/data_*/Arcminute.dll; then echo "Development code is in the release build"; exit 1; fi

# Portable zip: the same app, told to keep its data next to itself.
W=dist/work; mkdir -p $W/portable/Arcminute; cp -r "$O"/. $W/portable/Arcminute/; echo "Keep this file to store data in the data folder next to the app." > $W/portable/Arcminute/portable.txt
python tools/zip_folder.py $W/portable "dist/Arcminute-$V-portable.zip"

# Installer: one program with the app packed inside.
C=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe; R="-r:System.IO.Compression.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Core.dll"; F="-nologo -optimize+ -platform:x64 -target:winexe -warnaserror+ -win32icon:installer\\Arcminute.ico -win32manifest:installer\\app.manifest"
echo "static class Build { public const string Version = \"$V\"; }" > $W/Version.cs
MSYS2_ARG_CONV_EXCL='*' $C $F $R -define:REMOVE -out:$W/Uninstall.exe 'dist\work\Version.cs' 'installer\Setup.cs'
mkdir -p $W/app; cp -r "$O"/. $W/app/; cp $W/Uninstall.exe $W/app/; python tools/zip_folder.py $W/app $W/payload.zip
MSYS2_ARG_CONV_EXCL='*' $C $F $R -resource:$W/payload.zip,payload.zip -out:dist/Arcminute-$V-setup.exe 'dist\work\Version.cs' 'installer\Setup.cs'
rm -rf $W; (cd dist && sha256sum Arcminute-$V-setup.exe Arcminute-$V-portable.zip > SHA256SUMS.txt && cat SHA256SUMS.txt); du -sh "$O" dist/*.exe dist/*.zip
