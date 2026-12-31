#!/usr/bin/env bash
# The whole update, from the button in the app to the new version starting. A server on this computer plays GitHub's part and the
# "new version" is a tiny program inside the real installer. Needs a development build. Refuses to run when Arcminute is installed.
cd "$(dirname "$0")/.."; K='HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Arcminute'; export MSYS2_ARG_CONV_EXCL='*'; { reg query "$K" > /dev/null 2>&1 || [ -e "$LOCALAPPDATA/Programs/Arcminute" ]; } && { echo "Arcminute is already installed here. Nothing was touched."; exit 1; }
T=$(mktemp -d); W=$(cygpath -m "$T"); C=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe; R="-r:System.IO.Compression.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.Core.dll"; F="-nologo -platform:x64 -target:winexe -win32icon:installer\\Arcminute.ico"; D="$T/my app"; bad=0; port=
ok() { if eval "$2"; then echo "ok    $1"; else echo "FAIL  $1"; bad=1; fi; }
make() { # make <version>: an installer whose app only notes that it was started
  local o="$W/$1"; mkdir -p "$o/app"; echo "static class Build { public const string Version = \"$1\"; }" > "$o/v.cs"; echo 'static class P { static void Main() { System.IO.File.WriteAllText(System.IO.Path.Combine(System.AppDomain.CurrentDomain.BaseDirectory, "started.txt"), "'$1'"); } }' > "$o/p.cs"
  $C $F -out:"$(cygpath -w "$o/app/Arcminute.exe")" "$(cygpath -w "$o/p.cs")" && $C $F $R -define:REMOVE -out:"$(cygpath -w "$o/app/Uninstall.exe")" "$(cygpath -w "$o/v.cs")" 'installer\Setup.cs' && python tools/zip_folder.py "$o/app" "$o/payload.zip" && $C $F $R -resource:"$(cygpath -w "$o/payload.zip")",payload.zip -out:"$(cygpath -w "$o/Arcminute-$1-setup.exe")" "$(cygpath -w "$o/v.cs")" 'installer\Setup.cs'; }
make 1.0.0 & make 9.9.9 & wait; "$T/1.0.0/Arcminute-1.0.0-setup.exe" /silent /dir "$(cygpath -w "$D")"; ok "old version is installed" "[ $? = 0 ] && [ -f '$D/Arcminute.exe' ]"; echo mine > "$D/my note.txt"
cat > "$T/serve.py" <<'P'
import hashlib, http.server, json, sys
f = open(sys.argv[1], "rb").read(); n = "Arcminute-9.9.9-setup.exe"
class H(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        me = "http://127.0.0.1:%d" % self.server.server_port; url = me + "/releases/download/v9.9.9/" + n
        b = json.dumps({"tag_name": "v9.9.9", "body": "**New**\n\n- Something new\n- Another thing", "assets": [{"name": n, "size": len(f), "digest": "sha256:" + hashlib.sha256(f).hexdigest(), "browser_download_url": url}]}).encode() if self.path == "/latest" else f if me + self.path == url else b""
        self.send_response(200 if b else 404); self.send_header("Content-Length", str(len(b))); self.end_headers(); [self.wfile.write(b[i:i + 16384]) for i in range(0, len(b), 16384)]  # one large write can stall on Windows' loopback
    def log_message(self, *a): print(self.path, flush=True)
s = http.server.ThreadingHTTPServer(("127.0.0.1", 0), H); open(sys.argv[2], "w").write(str(s.server_port)); s.serve_forever()
P
python "$W/serve.py" "$W/9.9.9/Arcminute-9.9.9-setup.exe" "$W/port" > "$T/asked.txt" 2>&1 & server=$!; for i in $(seq 50); do [ -s "$T/port" ] && break; sleep 0.1; done; port=$(cat "$T/port")
app() { timeout 60 ./g.sh --audio-driver Dummy --resolution 1920x1080 -- --data "$W/data" --windowed --updates "http://127.0.0.1:$port" "$@" > "$T/app.txt" 2>&1; }
app --shots "$W/shots" profile wait=1.5 shot=home click='Update available' wait=0.3 shot=manual has='Open the download page' has='Update now'; ok "a copy without installer only gets the page" "grep -q 'PASS shows Open the download page' '$T/app.txt' && grep -q 'FAIL missing Update now' '$T/app.txt'"; ok "checks by itself, once" "[ \$(grep -c latest '$T/asked.txt') = 1 ]"; ok "downloads nothing by itself" "! grep -q download '$T/asked.txt'"
n=$(grep -c latest "$T/asked.txt"); app --every 2 --shots "$W/shots" profile wait=7; k=$(($(grep -c latest "$T/asked.txt") - n)); ok "checks again whenever the time is up ($k in 7 s, every 2 s)" "[ $k -ge 3 ] && [ $k -le 5 ]"; n=$((n + k))
app --installed "$(cygpath -w "$D")" --shots "$W/shots" profile wait=1.5 open=settings click=About click='Check for updates' wait=1.5 shot=box click='Update now' wait=20; for i in $(seq 60); do [ -f "$D/started.txt" ] && break; sleep 0.25; done
ok "the button checks again" "[ \$(grep -c latest '$T/asked.txt') -ge \$((n + 2)) ]"; ok "one download was enough" "[ \$(grep -c download '$T/asked.txt') = 1 ]"; ok "the new version was installed and started" "grep -q 9.9.9 '$D/started.txt'"; ok "Windows lists the new version" "reg query '$K' /v DisplayVersion | grep -q 9.9.9"; ok "other files stay" "[ -f '$D/my note.txt' ]"
kill $server; [ $bad = 0 ] || { cat "$T/asked.txt"; tail -20 "$T/app.txt"; }; [ -n "$KEEP" ] && mkdir -p "$KEEP" && cp "$T"/shots/*.png "$KEEP/"; sleep 1; "$D/Uninstall.exe" /silent; for i in $(seq 40); do [ -e "$D/Uninstall.exe" ] || break; sleep 0.25; done; ok "removed again" "! reg query '$K' > /dev/null 2>&1"; sleep 1; rm -rf "$T"; rm -f "$TEMP"/arcminute-uninstall-*.exe; rm -rf "$TEMP/Arcminute update"
[ $bad = 0 ] && echo "UPDATE OK" || { echo "UPDATE FAILED"; exit 1; }
