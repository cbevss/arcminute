using System.Diagnostics;
using Arcminute.Core;
using Godot;

namespace Arcminute.Game;

/// <summary>Looks for a new version at the start and every two hours while Arcminute is open. Nothing is downloaded or installed before the player asks for it.</summary>
public static class Updater
{
    static Updates? web; static double next, every = Updates.Every; static bool busy, told, wanted; static string? ready; public static Update? Found { get; private set; } public static string Status { get; private set; } = ""; /// <summary>Raised when the status text or the update found has changed.</summary>
    public static event Action? Changed; static double Now => System.Environment.TickCount64 / 1000.0; static bool Playing => App.Current is Runner or AudioRunner || Together.Playing;
    static string Folder => Path.Combine(Path.GetTempPath(), "Arcminute update");
    /// <summary>The folder of a copy that the installer put there. The portable version and development builds have none.</summary>
    static string? Home { get; set; }
    public static bool CanInstall => Home != null && Found is { File: not "" };
    public static void Start(string[] args)
    {
        string dir = Path.GetDirectoryName(OS.GetExecutablePath()) ?? "."; if (File.Exists(Path.Combine(dir, "installed-files.txt"))) Home = dir;
#if DEBUG
        // Development builds never ask GitHub by themselves. Tests name a stand-in on this computer.
        string? Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; } Home = Arg("--installed"); if (Arg("--updates") is not { } local) return; web = new(local); if (Arg("--every") is { } sec) every = double.Parse(sec, System.Globalization.CultureInfo.InvariantCulture);
#else
        if (args.Contains("--perf")) return; web = new();
#endif
        System.Threading.Tasks.Task.Run(() => Updates.Clean(Folder));
    }
    /// <summary>Called once a frame. A check that falls due during a run waits until the run is over.</summary>
    public static void Tick() { if (web == null || Playing) return; if (!busy && Now >= next) Check(false); if (Found != null && !told) { told = true; if (!App.HasOverlay) App.Toast($"Arcminute {Found.Version} is available."); } }
    public static void Check(bool asked)
    {
        if (asked && web != null) { wanted = true; Say("Looking for a new version"); } if (busy) return; if (web is not { } w) { if (asked) Say("This build does not look for updates."); return; } busy = true;
        App.Later(() => w.Check().GetAwaiter().GetResult(), t =>
        {
            bool shown = wanted; busy = wanted = false; next = Now + every; if (!t.IsCompletedSuccessfully) { if (shown || Found == null) Say(Why(t.Exception, "The check did not work. Try again later.")); return; }
            Found = t.Result ?? Found; string at = DateTime.Now.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture); Say(Found != null ? $"Version {Found.Version} is available." : $"You have the newest version. Checked at {at}."); if (Found != null && shown && !Playing) { told = true; Show(); }
        });
    }
    /// <summary>The first message in a chain of errors that was written for the player.</summary>
    public static string Why(Exception? e, string other) { for (; e != null; e = e.InnerException) if (e is UpdateProblem) return e.Message; return other; }
    static void Say(string s) { Status = s; Changed?.Invoke(); }
    public static void Show() { if (Found != null && !App.HasOverlay) App.Overlay(new UpdateBox()); }
    public static System.Threading.Tasks.Task<string> Download(Action<double> progress, CancellationToken stop) { var (w, u) = (web!, Found!); return System.Threading.Tasks.Task.Run(() => w.Download(u, Folder, progress, stop)); }
    /// <summary>Closes Arcminute and lets the installer take over. Unsaved work is asked about first.</summary>
    public static void Install(string file) { ready = file; App.Quit(); }
    public static void Stay() => ready = null;
    /// <summary>The last step of closing. The file is checked once more, because it is about to be run.</summary>
    public static void Finish()
    {
        if (ready is not { } f || Home is not { } dir || Found is not { } u) return; ready = null; try { if (!Updates.Good(f, u)) return; var i = new ProcessStartInfo(f) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }; foreach (var a in new[] { "/update", "/dir", dir, "/wait", System.Environment.ProcessId.ToString() }) i.ArgumentList.Add(a); Process.Start(i)?.Dispose(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception) { GD.PushError("The installer did not start: " + e.Message); }
    }
}

/// <summary>What is new, and the button that installs it.</summary>
public partial class UpdateBox : Overlay
{
    readonly CancellationTokenSource stop = new(); Label text = null!; ProgressBar bar = null!; Button go = null!; System.Threading.Tasks.Task<string>? work; double part;
    protected override void Fill()
    {
        var u = Updater.Found!; Box.Add(Ui.Text($"Arcminute {u.Version} is available", Ui.T.Head), Ui.Text($"You have {Brand.Version}.", Ui.T.Body, Look.Muted)); if (u.News.Count > 0) { var l = Ui.Col(6); foreach (var n in u.News) l.AddChild(Ui.Text(n, Ui.T.Body, null, true, 560)); var sc = Ui.Scroll(l); void Fit() => sc.CustomMinimumSize = new(0, Math.Min(250, l.GetCombinedMinimumSize().Y)); l.MinimumSizeChanged += Fit; l.Resized += Fit; Box.Add(Ui.Text("What is new", Ui.T.Strong), sc); }
        text = Ui.Text(!Updater.CanInstall ? "This copy was not installed with the installer, so download the new version from its page and replace the old files." : $"Arcminute downloads {Math.Max(1, u.Size / 1048576.0):0} MB, closes, updates and opens again. Your settings, history and drills stay.{(Together.Open ? " This also ends your room." : "")}", Ui.T.Body, null, true, 580); bar = new ProgressBar { MaxValue = 1, ShowPercentage = false, CustomMinimumSize = new(0, 8), Visible = false };
        go = Updater.CanInstall ? Ui.Button("Update now", Load, "Primary") : Ui.Button("Open the download page", Page, "Primary"); Box.Add(text, bar, Ui.Row(12, go, Updater.CanInstall ? Ui.Button("Read more", Page, "Quiet", "Opens the release page in your browser") : null, Ui.Button("Not now", Close, "Outline"))); go.CallDeferred(Control.MethodName.GrabFocus);
    }
    static void Page() => OS.ShellOpen(Updater.Found!.Page);
    void Load() { if (work != null) return; go.Disabled = true; bar.Visible = true; part = 0; text.Text = "Downloading"; work = Updater.Download(p => Interlocked.Exchange(ref part, p), stop.Token); }
    public override void _Process(double d)
    {
        if (work == null) return; bar.Value = Interlocked.CompareExchange(ref part, 0, 0); if (bar.Value > 0) text.Text = $"Downloading, {bar.Value:0%}"; if (!work.IsCompleted) return; var w = work; work = null; if (w.IsCompletedSuccessfully) { var f = w.Result; Close(); Updater.Install(f); return; } bar.Visible = false; go.Disabled = false; go.Text = "Try again"; go.GrabFocus(); text.Text = Updater.Why(w.Exception, "The download did not work. Try again later.");
    }
    public override void _ExitTree() { if (work != null) { _ = work.ContinueWith(t => _ = t.Exception, System.Threading.Tasks.TaskScheduler.Default); work = null; } stop.Cancel(); }
}
