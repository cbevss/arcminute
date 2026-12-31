// The Windows installer and, compiled with REMOVE defined, the uninstaller. Built by tools/release.sh with the C# compiler
// that is part of Windows, so this file is limited to C# 5. Installs for the current user only: no administrator rights, no network.
// The app starts it with /update /dir <folder> /wait <process> after downloading a new version.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle(Info.Title)]
[assembly: AssemblyProduct("Arcminute")]
[assembly: AssemblyVersion(Build.Version + ".0")]
[assembly: AssemblyFileVersion(Build.Version + ".0")]

static class Info
{
#if REMOVE
    public const string Title = "Arcminute uninstaller";
#else
    public const string Title = "Arcminute setup";
#endif
    public const string App = "Arcminute", Exe = "Arcminute.exe", Remover = "Uninstall.exe", List = "installed-files.txt", Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Arcminute";
    public static string DefaultDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", App); } }
    public static string DataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), App); } }
    public static string StartLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), App + ".lnk"); } }
    public static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), App + ".lnk"); } }
    public static string Installed { get { using (var k = Registry.CurrentUser.OpenSubKey(Key)) { var s = k == null ? null : k.GetValue("InstallLocation") as string; return s != null && File.Exists(Path.Combine(s, List)) ? s : null; } } }
}

/// <summary>A problem the player can act on. The message is shown as it is.</summary>
class SetupException : Exception { public readonly int Code; public SetupException(string m, int code) : base(m) { Code = code; } }

static class Work
{
    /// <summary>Full path of an entry, refusing anything that would land outside the folder.</summary>
    public static string Inside(string dir, string rel)
    {
        string root = Path.GetFullPath(dir).TrimEnd('\\') + "\\", p = Path.GetFullPath(Path.Combine(root, rel.Replace('/', '\\')));
        if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new SetupException("A file name points outside the Arcminute folder: " + rel, 1); return p;
    }
    public static void CheckClosed(string dir)
    {
        // Windows and virus scanners can hold the file for a moment after the app has closed.
        var exe = Path.Combine(dir, Info.Exe); if (!File.Exists(exe)) return;
        for (int i = 0; ; i++)
            try { using (File.Open(exe, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return; }
            catch (IOException) { if (i == 20) throw new SetupException("Arcminute is running. Close it, then try again.", 2); Thread.Sleep(200); }
            catch (UnauthorizedAccessException) { if (i == 20) throw new SetupException("Arcminute is running, or Windows does not allow changes in " + dir + ". Close it, then try again.", 2); Thread.Sleep(200); }
    }
    static string[] Listed(string dir) { var f = Path.Combine(dir, Info.List); return File.Exists(f) ? File.ReadAllLines(f, Encoding.UTF8).Where(x => x.Length > 0).ToArray() : new string[0]; }

    /// <summary>Deletes only files this installer put there, then folders that are left empty. Anything else in the folder stays.</summary>
    static void DeleteListed(string dir, Action<int> progress)
    {
        var files = Listed(dir); var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase); string root = Path.GetFullPath(dir).TrimEnd('\\');
        for (int i = 0; i < files.Length; i++)
        {
            var p = Inside(dir, files[i]); if (File.Exists(p)) { File.SetAttributes(p, FileAttributes.Normal); Retry(() => File.Delete(p)); }
            for (var d = Path.GetDirectoryName(p); d != null && d.Length > root.Length; d = Path.GetDirectoryName(d)) folders.Add(d); progress(i * 100 / files.Length);
        }
        File.Delete(Path.Combine(dir, Info.List));
        foreach (var d in folders.OrderByDescending(x => x.Length)) if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
    }
    /// <summary>Virus scanners can hold a new file for a moment.</summary>
    static void Retry(Action a) { for (int i = 0; ; i++) try { a(); return; } catch (IOException) { if (i == 24) throw; Thread.Sleep(200); } catch (UnauthorizedAccessException) { if (i == 24) throw; Thread.Sleep(200); } }

#if !REMOVE
    /// <summary>A folder that already holds something else gets an Arcminute folder inside it.</summary>
    public static string Target(string chosen)
    {
        if (string.IsNullOrWhiteSpace(chosen) || !Path.IsPathRooted(chosen)) throw new SetupException("Choose a full folder path, such as " + Info.DefaultDir + ".", 1);
        string dir; try { dir = Path.GetFullPath(chosen.Trim()); } catch (Exception) { throw new SetupException("That folder name cannot be used.", 1); }
        if (File.Exists(Path.Combine(dir, Info.List)) || !Directory.Exists(dir) || !Directory.EnumerateFileSystemEntries(dir).Any()) return Path.GetPathRoot(dir) == dir ? Path.Combine(dir, Info.App) : dir;
        dir = Path.Combine(dir, Info.App); if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any() && !File.Exists(Path.Combine(dir, Info.List))) throw new SetupException(dir + " already has other files in it. Choose another folder.", 1); return dir;
    }
    public static void Install(string dir, bool desktop, Action<int> progress)
    {
        if (!Environment.Is64BitOperatingSystem) throw new SetupException("Arcminute needs 64-bit Windows.", 1);
        CheckClosed(dir); var old = Info.Installed; var stage = dir.TrimEnd('\\') + ".installing"; bool made = !Directory.Exists(dir);
        try
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, true); Directory.CreateDirectory(stage); var files = new List<string>(); long total, done = 0;
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip")) using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
            {
                var entries = zip.Entries.Where(e => !e.FullName.EndsWith("/")).ToArray(); total = entries.Sum(e => e.Length);
                var drive = new DriveInfo(Path.GetPathRoot(stage)); if (drive.AvailableFreeSpace < total + (50L << 20)) throw new SetupException("Not enough free space on " + drive.Name + " Arcminute needs " + (total >> 20) + " MB.", 1);
                var buf = new byte[1 << 18];
                foreach (var e in entries) { var p = Inside(stage, e.FullName); Directory.CreateDirectory(Path.GetDirectoryName(p)); using (var i = e.Open()) using (var o = File.Create(p)) for (int n; (n = i.Read(buf, 0, buf.Length)) > 0;) { o.Write(buf, 0, n); done += n; progress((int)(done * 90 / total)); } files.Add(e.FullName); }
            }
            // Everything is unpacked. Only now does an older version get replaced.
            CheckClosed(dir); Directory.CreateDirectory(dir); DeleteListed(dir, x => { }); File.WriteAllLines(Path.Combine(dir, Info.List), files, new UTF8Encoding(false));
            for (int i = 0; i < files.Count; i++) { string from = Inside(stage, files[i]), to = Inside(dir, files[i]); Directory.CreateDirectory(Path.GetDirectoryName(to)); if (File.Exists(to)) Retry(() => File.Delete(to)); Retry(() => File.Move(from, to)); progress(90 + i * 9 / files.Count); }
            Directory.Delete(stage, true);
            if (old != null && !string.Equals(Path.GetFullPath(old).TrimEnd('\\'), dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) { CheckClosed(old); DeleteListed(old, x => { }); if (!Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old); }
            Link.Make(Info.StartLink, dir); if (desktop) Link.Make(Info.DesktopLink, dir);
            using (var k = Registry.CurrentUser.CreateSubKey(Info.Key))
            {
                string rm = "\"" + Path.Combine(dir, Info.Remover) + "\""; k.SetValue("DisplayName", Info.App); k.SetValue("DisplayVersion", Build.Version); k.SetValue("Publisher", Info.App); k.SetValue("DisplayIcon", Path.Combine(dir, Info.Remover)); k.SetValue("InstallLocation", dir); k.SetValue("UninstallString", rm); k.SetValue("QuietUninstallString", rm + " /silent");
                k.SetValue("EstimatedSize", (int)(total >> 10), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            progress(100);
        }
        catch (Exception e)
        {
            try { if (Directory.Exists(stage)) Directory.Delete(stage, true); if (made && Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); } catch (Exception) { }
            if (e is UnauthorizedAccessException) throw new SetupException("Windows does not allow writing to " + dir + ". Choose another folder.", 1); throw;
        }
    }
#else
    public static void Remove(string dir, bool data, Action<int> progress)
    {
        if (!File.Exists(Path.Combine(dir, Info.List))) throw new SetupException("There is no installed copy of Arcminute in " + dir + ".", 1);
        CheckClosed(dir); DeleteListed(dir, progress); if (!Directory.EnumerateFileSystemEntries(dir).Any()) Retry(() => Directory.Delete(dir));
        // Shortcuts and the entry in Windows settings are only removed when they belong to this copy.
        foreach (var l in new[] { Info.StartLink, Info.DesktopLink }) if (File.Exists(l) && string.Equals(Link.Target(l), Path.Combine(dir, Info.Exe), StringComparison.OrdinalIgnoreCase)) File.Delete(l);
        bool ours; using (var k = Registry.CurrentUser.OpenSubKey(Info.Key)) ours = k != null && string.Equals(k.GetValue("InstallLocation") as string, dir, StringComparison.OrdinalIgnoreCase); if (ours) Registry.CurrentUser.DeleteSubKeyTree(Info.Key, false);
        if (data && Directory.Exists(Info.DataDir)) Directory.Delete(Info.DataDir, true); progress(100);
    }
#endif
}

static class Link
{
    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int max, IntPtr find, uint flags);
        void GetIDList(out IntPtr id); void SetIDList(IntPtr id);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
        void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int max, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr w, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
    }
    public static void Make(string file, string dir)
    {
        var l = (IShellLinkW)new ShellLink(); l.SetPath(Path.Combine(dir, Info.Exe)); l.SetWorkingDirectory(dir); l.SetIconLocation(Path.Combine(dir, Info.Remover), 0); l.SetDescription("Offline aim and audio trainer");
        Directory.CreateDirectory(Path.GetDirectoryName(file)); ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(file, true); Marshal.FinalReleaseComObject(l);
    }
    public static string Target(string file) { var l = (IShellLinkW)new ShellLink(); try { ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Load(file, 0); var s = new StringBuilder(1024); l.GetPath(s, s.Capacity, IntPtr.Zero, 4); return s.ToString(); } catch (Exception) { return ""; } finally { Marshal.FinalReleaseComObject(l); } }
}

class Window : Form
{
    static readonly Color Back = Color.FromArgb(30, 32, 34), Raised = Color.FromArgb(46, 49, 52), Ink = Color.FromArgb(243, 238, 228), Muted = Color.FromArgb(178, 176, 170), Accent = Color.FromArgb(240, 69, 43);
    readonly Label head = new Label(), text = new Label(), error = new Label(); readonly Button go = new Button(), stop = new Button(), browse = new Button(); readonly TextBox path = new TextBox(); readonly CheckBox check = new CheckBox(); readonly ProgressBar bar = new ProgressBar();
    readonly string dir; readonly bool auto; bool busy, done; public int Code = 3;

    /// <param name="auto">Started by the app itself: installs at once and opens the app again. Problems stay on screen.</param>
    public Window(string dir, bool auto)
    {
        this.dir = dir; this.auto = auto; if (auto) Shown += delegate { Start(); }; SuspendLayout(); AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi; ClientSize = new Size(560, 330); FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; BackColor = Back; ForeColor = Ink; Font = new Font("Segoe UI", 10); Text = Info.Title; Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Put(head, 32, 26, 496, 40); head.Font = new Font("Segoe UI Semibold", 18); Put(text, 32, 74, 496, 72); text.ForeColor = Muted; Put(path, 32, 156, 380, 28); path.BackColor = Raised; path.ForeColor = Ink; path.BorderStyle = BorderStyle.FixedSingle; path.AccessibleName = "Install folder"; Put(browse, 424, 154, 104, 30); browse.Text = "Change..."; Put(check, 32, 196, 496, 28); Put(bar, 32, 160, 496, 14); Put(error, 32, 228, 496, 44); error.ForeColor = Color.FromArgb(255, 150, 125);
        Put(stop, 274, 278, 104, 34); Put(go, 390, 278, 138, 34); foreach (var b in new[] { go, stop, browse }) { b.FlatStyle = FlatStyle.Flat; b.BackColor = Raised; b.ForeColor = Ink; b.FlatAppearance.BorderColor = Color.FromArgb(92, 96, 99); } go.BackColor = Accent; go.ForeColor = Color.Black; go.FlatAppearance.BorderColor = Accent; bar.Visible = false; AcceptButton = go; CancelButton = stop; stop.Text = "Cancel";
        go.Click += delegate { if (done) Finish(true); else Start(); }; stop.Click += delegate { Close(); }; FormClosing += (s, e) => e.Cancel = busy;
#if REMOVE
        head.Text = "Remove Arcminute?"; text.Text = "This removes the app from\r\n" + dir; path.Visible = browse.Visible = false; check.Text = "Also delete my settings, history, replays and drills"; check.Visible = Directory.Exists(Info.DataDir); go.Text = "Remove";
#else
        bool update = Info.Installed != null; head.Text = (update ? "Update Arcminute to " : "Install Arcminute ") + Build.Version; text.Text = "A free offline aim and audio trainer. It installs for your Windows account only and needs no administrator rights." + (update ? " Your settings and history stay." : ""); path.Text = dir; check.Text = "Add a desktop shortcut"; check.Checked = !update || File.Exists(Info.DesktopLink); go.Text = update ? "Update" : "Install";
        browse.Click += delegate { using (var d = new FolderBrowserDialog { Description = "Choose where to install Arcminute", SelectedPath = path.Text }) if (d.ShowDialog(this) == DialogResult.OK) path.Text = d.SelectedPath; };
#endif
        ResumeLayout(false); PerformLayout(); ActiveControl = go;
    }
    void Put(Control c, int x, int y, int w, int h) { c.SetBounds(x, y, w, h); Controls.Add(c); }
    void Start()
    {
        error.Text = ""; bool tick = check.Checked; string to = dir;
#if !REMOVE
        try { to = Work.Target(path.Text); path.Text = to; } catch (SetupException e) { error.Text = e.Message; return; }
#endif
        busy = true; path.Visible = browse.Visible = check.Visible = false; go.Enabled = stop.Enabled = false; bar.Visible = true; bar.Value = 0; int last = 0; Action<int> progress = v => { if (v != last) { last = v; BeginInvoke((Action)(() => bar.Value = Math.Min(100, v))); } };
        var t = new Thread(() =>
        {
            Exception bad = null;
#if REMOVE
            try { Work.Remove(to, tick, progress); } catch (Exception e) { bad = e; }
#else
            try { Work.Install(to, tick, progress); } catch (Exception e) { bad = e; }
#endif
            BeginInvoke((Action)(() => Ended(bad, to)));
        }); t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    void Ended(Exception bad, string to)
    {
        busy = false; go.Enabled = stop.Enabled = true; bar.Visible = false;
        if (bad != null)
        {
            error.Text = bad is SetupException ? bad.Message : "It did not finish: " + bad.Message; go.Text = "Try again"; check.Visible = true;
#if !REMOVE
            path.Visible = browse.Visible = true;
#endif
            return;
        }
        done = true; Code = 0; check.Visible = false;
#if REMOVE
        head.Text = "Arcminute is removed"; text.Text = Directory.Exists(Info.DataDir) ? "Your settings and history are still in\r\n" + Info.DataDir : "Your settings and history were deleted too."; if (Directory.Exists(to)) text.Text += "\r\nFiles that Arcminute did not install are still in its folder."; go.Text = "Close"; stop.Visible = false;
#else
        head.Text = "Arcminute is ready"; text.Text = "You will find it in the Start menu. To remove it, open Windows Settings, Apps."; path.Text = to; go.Text = "Start Arcminute"; stop.Text = "Close"; if (auto) { Finish(true); return; }
#endif
        go.Focus();
    }
    void Finish(bool start)
    {
#if !REMOVE
        try { Process.Start(new ProcessStartInfo(Path.Combine(path.Text, Info.Exe)) { WorkingDirectory = path.Text, UseShellExecute = true }); } catch (Exception e) { error.Text = "Windows did not start it: " + e.Message; return; }
#endif
        Close();
    }
}

static class Program
{
    static string Value(string[] a, string name) { int i = Array.FindIndex(a, x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    static bool Has(string[] a, string name) { return a.Any(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase)); }

    /// <summary>Gives the program that started this one time to close.</summary>
    static void Wait(string[] a) { int id; if (int.TryParse(Value(a, "/wait"), out id)) try { Process.GetProcessById(id).WaitForExit(15000); } catch (ArgumentException) { } }

    [STAThread]
    static int Main(string[] a)
    {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); bool silent = Has(a, "/silent");
        try
        {
#if REMOVE
            var dir = Value(a, "/from");
            if (dir == null)
            {
                // A running program cannot delete itself, so a copy in the temporary folder does the work.
                dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); var temp = Path.Combine(Path.GetTempPath(), "arcminute-uninstall-" + Guid.NewGuid().ToString("N") + ".exe"); File.Copy(Application.ExecutablePath, temp);
                Process.Start(new ProcessStartInfo(temp, "/from \"" + dir + "\" /wait " + Process.GetCurrentProcess().Id + (silent ? " /silent" : "") + (Has(a, "/deletedata") ? " /deletedata" : "")) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }); return 0;
            }
            Wait(a);
            if (silent) { Work.Remove(dir, Has(a, "/deletedata"), x => { }); return 0; }
#else
            var dir = Value(a, "/dir") ?? Info.Installed ?? Info.DefaultDir; Wait(a);
            if (silent) { Work.Install(Work.Target(dir), Has(a, "/desktop"), x => { }); return 0; }
#endif
            var w = new Window(dir, Has(a, "/update")); Application.Run(w); return w.Code;
        }
        catch (Exception e) { if (silent) Console.Error.WriteLine(e.Message); else MessageBox.Show(e.Message, Info.Title, MessageBoxButtons.OK, MessageBoxIcon.Error); var s = e as SetupException; return s == null ? 1 : s.Code; }
    }
}
