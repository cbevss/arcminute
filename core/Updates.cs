using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Arcminute.Core.Friends;

namespace Arcminute.Core;

/// <summary>A newer version. Without File there is nothing this version may install by itself, only a page to open.</summary>
public sealed record Update(string Version, string Page, string File, string Url, long Size, string Sha, IReadOnlyList<string> News);

/// <summary>A problem described in words for the player.</summary>
public sealed class UpdateProblem : IOException { public UpdateProblem(string m, Exception? e = null) : base(m, e) { } }

/// <summary>
/// Looks for a newer release and downloads its installer. The request carries nothing about the player, only the program's name and version.
/// An installer is only accepted from the project's own releases, with the exact size and checksum that GitHub lists for it.
/// </summary>
public sealed class Updates : IDisposable
{
    public const string Repo = "https://github.com/cbevss/arcminute", Api = "https://api.github.com/repos/cbevss/arcminute/releases/latest"; public const double Every = 2 * 3600; const long MaxFile = 400L << 20; const int MaxAnswer = 1 << 20;
    readonly string api, repo; readonly HttpClient web = new(new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(10), PooledConnectionIdleTimeout = TimeSpan.FromSeconds(10) }) { Timeout = Timeout.InfiniteTimeSpan }; /// <summary>A connection may be slow for as long as it likes, but silent only this long.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(20);
    /// <param name="local">Another place to ask instead of GitHub, which only tests use.</param>
    public Updates(string? local = null) { api = local == null ? Api : local + "/latest"; repo = local ?? Repo; web.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(Brand.Name, Brand.Version)); web.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json, application/octet-stream;q=0.9"); }

    /// <summary>The newest version, or nothing when this one is up to date. Throws UpdateProblem with the reason.</summary>
    public async Task<Update?> Check(string current = Brand.Version, CancellationToken stop = default)
    {
        using var t = CancellationTokenSource.CreateLinkedTokenSource(stop); t.CancelAfter(20_000); try
        {
            using var r = await web.GetAsync(api, HttpCompletionOption.ResponseHeadersRead, t.Token).ConfigureAwait(false); if (r.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) throw new UpdateProblem("GitHub is not answering more questions right now. Try again in an hour."); if (!r.IsSuccessStatusCode) throw new UpdateProblem("GitHub did not answer as expected. Try again later.");
            using var s = await r.Content.ReadAsStreamAsync(t.Token).ConfigureAwait(false); var b = new MemoryStream(); var buf = new byte[16384]; for (int n; (n = await s.ReadAsync(buf, t.Token).ConfigureAwait(false)) > 0;) { b.Write(buf, 0, n); if (b.Length > MaxAnswer) throw new InvalidDataException(); } return Parse(b.ToArray(), current, repo);
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException and not UpdateProblem && !stop.IsCancellationRequested) { throw new UpdateProblem("GitHub could not be reached. Check your internet connection.", e); }
        catch (Exception e) when (e is InvalidDataException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException) { throw new UpdateProblem("GitHub did not answer as expected. Try again later.", e); }
    }
    /// <summary>Reads GitHub's description of the newest release.</summary>
    public static Update? Parse(byte[] json, string current, string repo = Repo)
    {
        using var d = JsonDocument.Parse(json); var o = d.RootElement; string tag = o.GetProperty("tag_name").GetString() ?? ""; if (!Regex.IsMatch(tag, @"\Av[0-9]{1,4}\.[0-9]{1,4}\.[0-9]{1,4}\z")) throw new InvalidDataException(); var v = tag[1..]; if (new Version(v) <= new Version(current) || Yes(o, "draft") || Yes(o, "prerelease")) return null;
        string page = $"{repo}/releases/tag/{tag}", name = $"{Brand.Name}-{v}-setup.exe", url = $"{repo}/releases/download/{tag}/{name}", sha = ""; long size = 0; foreach (var a in o.GetProperty("assets").EnumerateArray()) if (Text(a, "name") == name && Text(a, "browser_download_url") == url && Regex.Match(Text(a, "digest"), @"\Asha256:([0-9a-f]{64})\z") is { Success: true } m && a.GetProperty("size").GetInt64() is > 0 and <= MaxFile and var n) { sha = m.Groups[1].Value; size = n; }
        return new(v, page, sha == "" ? "" : name, sha == "" ? "" : url, size, sha, News(Text(o, "body")));
    }
    static bool Yes(JsonElement o, string n) => o.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.True; static string Text(JsonElement o, string n) => o.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString()! : "";
    /// <summary>The points under "New" in the release notes, as plain text.</summary>
    static List<string> News(string body)
    {
        var l = new List<string>(); bool on = false; foreach (var raw in body.Split('\n')) { var s = raw.Trim(); if (s.StartsWith("- ") || s.StartsWith("* ")) { if (on && l.Count < 12) { var x = FriendStore.Clean(Regex.Replace(Regex.Replace(s[2..], @"\[([^\]]*)\]\([^)]*\)", "$1"), @"\*\*|`", ""), 220); if (x != "") l.Add(x); } } else if (s != "") on = s.Trim('*', '#', ' ', ':').Equals("New", StringComparison.OrdinalIgnoreCase); } return l;
    }

    /// <summary>Downloads the installer into a folder and returns its path. A file that differs in any way from what GitHub lists is deleted and refused.</summary>
    /// <param name="progress">Told how much is done, from 0 to 1, on another thread.</param>
    public async Task<string> Download(Update u, string folder, Action<double>? progress = null, CancellationToken stop = default)
    {
        if (u.File == "") throw new UpdateProblem("This version has to be downloaded from its page."); var to = Path.Combine(folder, u.File); var part = to + ".part"; try
        {
            Directory.CreateDirectory(folder); if (System.IO.File.Exists(to)) { if (Good(to, u)) return to; System.IO.File.Delete(to); }
            // A dropped connection gets two more tries before the player hears about it.
            for (int n = 1; ; n++) try { await Fetch(u, part, progress, stop).ConfigureAwait(false); break; } catch (Exception e) when (n < 3 && !stop.IsCancellationRequested && Dropped(e)) { await Task.Delay(500 * n, stop).ConfigureAwait(false); }
            if (!Good(part, u)) throw new InvalidDataException(); System.IO.File.Move(part, to, true); return to;
        }
        catch (Exception e)
        {
            try { System.IO.File.Delete(part); } catch (Exception x) when (x is IOException or UnauthorizedAccessException) { } if (stop.IsCancellationRequested) throw new OperationCanceledException(stop); if (e is UpdateProblem) throw;
            throw new UpdateProblem(e is InvalidDataException ? "The downloaded file is not the one GitHub lists, so it was deleted. Try again later." : Dropped(e) ? "The download stopped. Check your internet connection and try again." : "The download could not be saved. Check that there is free space on your disk.", e);
        }
    }
    static bool Dropped(Exception e) => e is HttpRequestException or OperationCanceledException or HttpIOException || e.InnerException is SocketException;
    async Task Fetch(Update u, string part, Action<double>? progress, CancellationToken stop)
    {
        using var t = CancellationTokenSource.CreateLinkedTokenSource(stop); t.CancelAfter(Patience); using var r = await web.GetAsync(u.Url, HttpCompletionOption.ResponseHeadersRead, t.Token).ConfigureAwait(false); if (!r.IsSuccessStatusCode) throw new UpdateProblem("GitHub did not hand over the file. Try again later."); if (r.Content.Headers.ContentLength is { } len && len != u.Size) throw new InvalidDataException();
        using var s = await r.Content.ReadAsStreamAsync(t.Token).ConfigureAwait(false); using var f = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None); var buf = new byte[1 << 17]; long done = 0; for (int n; (n = await s.ReadAsync(buf, t.Token).ConfigureAwait(false)) > 0;) { t.CancelAfter(Patience); done += n; if (done > u.Size) throw new InvalidDataException(); await f.WriteAsync(buf.AsMemory(0, n), t.Token).ConfigureAwait(false); progress?.Invoke(done / (double)u.Size); } f.Flush(true);
    }
    /// <summary>Whether a file is exactly the installer of this version.</summary>
    public static bool Good(string file, Update u) { using var f = System.IO.File.OpenRead(file); return u.Sha != "" && f.Length == u.Size && Convert.ToHexString(SHA256.HashData(f)).Equals(u.Sha, StringComparison.OrdinalIgnoreCase); }
    /// <summary>Removes installers that were left from earlier updates.</summary>
    public static void Clean(string folder) { try { if (Directory.Exists(folder)) foreach (var f in Directory.EnumerateFiles(folder, Brand.Name + "-*-setup.exe*")) System.IO.File.Delete(f); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
    public void Dispose() => web.Dispose();
}
