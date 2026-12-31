#!/usr/bin/env bash
# Installs, updates and removes the built installer in a temporary folder. Refuses to run when Arcminute is already installed for this account.
cd "$(dirname "$0")/.."; S=$(ls dist/Arcminute-*-setup.exe) || exit 1; K='HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Arcminute'; T=$(mktemp -d); D="$T/A ünï folder/Arcminute"; W=$(cygpath -w "$D"); LNK="$APPDATA/Microsoft/Windows/Start Menu/Programs/Arcminute.lnk"; bad=0; export MSYS2_ARG_CONV_EXCL='*'
{ reg query "$K" > /dev/null 2>&1 || [ -e "$LOCALAPPDATA/Programs/Arcminute" ]; } && { echo "Arcminute is already installed here. Nothing was touched."; exit 1; }
ok() { if eval "$2"; then echo "ok    $1"; else echo "FAIL  $1"; bad=1; fi; }
gone() { for i in $(seq 40); do [ -e "$D/Uninstall.exe" ] || break; sleep 0.5; done; sleep 1; }
"$S" /silent /dir "$W"; ok "installs" "[ $? = 0 ]"
ok "every file matches the release" "diff -r dist/Arcminute '$D' | grep -v -e 'installed-files.txt' -e 'Uninstall.exe' | wc -l | grep -qx 0"
ok "start menu shortcut" "[ -f '$LNK' ]"; ok "listed in Windows settings" "reg query '$K' /v UninstallString | grep -q Uninstall.exe"; ok "no unpacking folder left" "[ ! -e '$D.installing' ]"
echo mine > "$D/my note.txt"; echo old > "$D/docs/old.md"; echo "docs/old.md" >> "$D/installed-files.txt"
"$S" /silent; ok "updates in place" "[ $? = 0 ] && [ -f '$D/Arcminute.exe' ]"; ok "update removes files of the old version" "[ ! -e '$D/docs/old.md' ]"; ok "update keeps other files" "[ -f '$D/my note.txt' ]"
python -c "import sys,time;f=open(sys.argv[1],'rb');time.sleep(9)" "$W\\Arcminute.exe" & sleep 1.5
"$S" /silent 2> /dev/null; ok "refuses while the app is in use" "[ $? = 2 ] && [ -f '$D/Arcminute.pck' ]"; wait
python -c "import sys,time;f=open(sys.argv[1],'rb');time.sleep(3)" "$W\\Arcminute.exe" & sleep 1
"$S" /silent; ok "waits when the file is only held for a moment" "[ $? = 0 ]"; wait
mkdir -p "$T/busy"; echo x > "$T/busy/x.txt"; "$S" /silent /dir "$(cygpath -w "$T/busy")"; ok "a folder with other files gets a folder inside, old copy goes" "[ -f '$T/busy/Arcminute/Arcminute.exe' ] && [ ! -e '$D/Arcminute.exe' ] && [ -f '$D/my note.txt' ]"
D="$T/busy/Arcminute"; "$S" /silent /dir "relative" 2> /dev/null; ok "refuses a relative folder" "[ $? = 1 ]"
"$D/Uninstall.exe" /silent; gone; ok "removes itself completely" "[ ! -e '$D' ]"; ok "leaves other files" "[ -f '$T/busy/x.txt' ]"; ok "shortcut gone" "[ ! -e '$LNK' ]"; ok "Windows entry gone" "! reg query '$K' > /dev/null 2>&1"
rm -rf "$T"; rm -f "$TEMP"/arcminute-uninstall-*.exe; [ $bad = 0 ] && echo "INSTALLER OK" || { echo "INSTALLER FAILED"; exit 1; }
