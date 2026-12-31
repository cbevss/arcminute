using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

/// <summary>Finding, downloading and refusing new versions. A stand-in on the loopback address plays GitHub's part.</summary>
public class UpdateTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "arcminute-update-test-" + Guid.NewGuid().ToString("N")); public void Dispose() { try { Directory.Delete(dir, true); } catch (IOException) { } }
    static readonly byte[] file = Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7)).ToArray(); static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    static string Answer(string repo, string v = "9.1.0", string? tag = null, string? digest = null, string? url = null, string? name = null, long? size = null, string extra = "", string body = "") { name ??= $"Arcminute-{v}-setup.exe"; return System.Text.Json.JsonSerializer.Serialize(new Dictionary<string, object?> { ["tag_name"] = tag ?? "v" + v, ["body"] = body, ["draft"] = extra == "draft", ["prerelease"] = extra == "prerelease", ["assets"] = new[] { new Dictionary<string, object?> { ["name"] = name, ["size"] = size ?? file.Length, ["digest"] = digest ?? "sha256:" + Sha(file), ["browser_download_url"] = url ?? $"{repo}/releases/download/v{v}/{name}" } } }); }
    static Update? Read(string json, string current = "1.0.0") => Updates.Parse(Encoding.UTF8.GetBytes(json), current);

    /// <summary>Answers each request with what the test hands it, and remembers what was asked.</summary>
    sealed class Stand : IDisposable
    {
        readonly TcpListener l = new(IPAddress.Loopback, 0); public readonly List<string> Asked = new(); public string Url => $"http://127.0.0.1:{((IPEndPoint)l.LocalEndpoint).Port}";
        public Stand(Func<string, (int Code, byte[] Body, int Claim)> f)
        {
            l.Start(); _ = Task.Run(async () => { try { while (true) { using var c = await l.AcceptTcpClientAsync(); var s = c.GetStream(); var b = new byte[8192]; int n = 0; while (!Encoding.ASCII.GetString(b, 0, n).Contains("\r\n\r\n")) { int k = await s.ReadAsync(b.AsMemory(n)); if (k == 0) break; n += k; } var q = Encoding.ASCII.GetString(b, 0, n); lock (Asked) Asked.Add(q); if (q == "") continue; var (code, body, claim) = f(q.Split(' ')[1]); try { await s.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {code} X\r\nContent-Length: {claim}\r\nConnection: close\r\n\r\n")); for (int k = 0; k < body.Length; k += 16384) await s.WriteAsync(body.AsMemory(k, Math.Min(16384, body.Length - k))); } catch (IOException) { } } } catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException) { } });
        }
        public void Dispose() => l.Stop();
    }
    static Stand Github(byte[]? send = null, int? claim = null, string? digest = null) { Stand? s = null; s = new(p => { if (p == "/latest") { var a = Encoding.UTF8.GetBytes(Answer(s!.Url, digest: digest)); return (200, a, a.Length); } var f = send ?? file; return (200, f, claim ?? f.Length); }); return s; }

    [Theory]
    [InlineData("1.2.0", "1.2.0", false)] [InlineData("1.2.0", "1.10.0", true)] [InlineData("1.10.0", "1.9.9", false)] [InlineData("1.9.9", "2.0.0", true)] [InlineData("1.3.0", "1.2.0", false)]
    public void OnlyNewerVersionsCount(string have, string there, bool found) => Assert.Equal(found, Read(Answer(Updates.Repo, there), have) != null);

    [Fact] public void DraftsAndTestVersionsAreNotOffered() { Assert.Null(Read(Answer(Updates.Repo, extra: "draft"))); Assert.Null(Read(Answer(Updates.Repo, extra: "prerelease"))); }

    [Fact]
    public void AnInstallerFromElsewhereOrWithoutChecksumIsNeverInstalled()
    {
        var good = Read(Answer(Updates.Repo))!; Assert.Equal("Arcminute-9.1.0-setup.exe", good.File); Assert.Equal(Updates.Repo + "/releases/tag/v9.1.0", good.Page);
        foreach (var bad in new[] { Answer("https://github.com/somebody/arcminute"), Answer(Updates.Repo, url: "http://github.com/cbevss/arcminute/releases/download/v9.1.0/Arcminute-9.1.0-setup.exe"), Answer(Updates.Repo, digest: ""), Answer(Updates.Repo, digest: "md5:abc"), Answer(Updates.Repo, name: "..\\evil.exe"), Answer(Updates.Repo, size: 0), Answer(Updates.Repo, size: 5L << 30) }) { var u = Read(bad)!; Assert.Equal("", u.File); Assert.Equal("", u.Url); }
    }
    [Theory] [InlineData("nightly")] [InlineData("v1.2")] [InlineData("v1.2.3/../../x")] [InlineData("v1.2.3\n")] [InlineData("")]
    public void StrangeTagsAreRefused(string tag) => Assert.Throws<InvalidDataException>(() => Read(Answer(Updates.Repo, tag: tag)));

    [Fact]
    public void NewsIsThePlainListUnderNew()
    {
        var u = Read(Answer(Updates.Repo, body: "Intro\r\n\r\n**New**\r\n\r\n- **Rooms** with [friends](https://x.example)\r\n- `Boards`\r\n\r\n**Good to know**\r\n\r\n- Not this\r\n"))!; Assert.Equal(new[] { "Rooms with friends", "Boards" }, u.News);
    }
    [Fact]
    public async Task ChecksDownloadsAndSaysNothingAboutThePlayer()
    {
        using var s = Github(); using var w = new Updates(s.Url); var u = (await w.Check("1.0.0"))!; double last = 0; var f = await w.Download(u, dir, p => last = p); Assert.Equal(file, File.ReadAllBytes(f)); Assert.Equal(1, last); Assert.True(Updates.Good(f, u)); Assert.Single(Directory.GetFiles(dir)); int asked = s.Asked.Count; Assert.Equal(f, await w.Download(u, dir)); Assert.Equal(asked, s.Asked.Count);
        foreach (var q in s.Asked) { var names = q.Split("\r\n").Skip(1).Where(x => x != "").Select(x => x.Split(':')[0]).Order().ToArray(); Assert.Equal(new[] { "Accept", "Host", "User-Agent" }, names); Assert.Contains($"User-Agent: Arcminute/{Brand.Version}\r\n", q); } Updates.Clean(dir); Assert.Empty(Directory.GetFiles(dir));
    }
    [Fact]
    public async Task AChangedOrBrokenDownloadIsDeleted()
    {
        var other = file.ToArray(); other[5]++; foreach (var (send, claim) in new[] { (other, other.Length), (file[..1000], 1000), (file[..1000], file.Length), (file.Concat(file).ToArray(), file.Length * 2) }) { using var s = Github(send, claim); using var w = new Updates(s.Url); var u = (await w.Check("1.0.0"))!; var e = await Assert.ThrowsAsync<UpdateProblem>(() => w.Download(u, dir)); Assert.Contains(claim == file.Length && send.Length < claim ? "stopped" : "deleted", e.Message); Assert.Empty(Directory.GetFiles(dir)); }
        using var g = Github(); using var x = new Updates(g.Url); var v = (await x.Check("1.0.0"))!; File.WriteAllText(Path.Combine(dir, v.File), "left over"); Assert.True(Updates.Good(await x.Download(v, dir), v));
    }
    [Fact]
    public async Task ADroppedDownloadIsTriedAgain()
    {
        int n = 0; Stand? s = null; s = new(p => { if (p == "/latest") { var a = Encoding.UTF8.GetBytes(Answer(s!.Url)); return (200, a, a.Length); } return ++n < 3 ? (200, file[..50_000], file.Length) : (200, file, file.Length); }); using (s) { using var w = new Updates(s.Url); var u = (await w.Check("1.0.0"))!; Assert.True(Updates.Good(await w.Download(u, dir), u)); Assert.Equal(3, n); }
    }
    [Fact]
    public async Task StoppingLeavesNothingBehind()
    {
        using var s = Github(); using var w = new Updates(s.Url); var u = (await w.Check("1.0.0"))!; using var c = new CancellationTokenSource(); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => w.Download(u, dir, _ => c.Cancel(), c.Token)); Assert.Empty(Directory.GetFiles(dir));
    }
    [Fact]
    public async Task ProblemsAreExplained()
    {
        using (var s = new Stand(_ => (403, Array.Empty<byte>(), 0))) { using var w = new Updates(s.Url); Assert.Contains("an hour", (await Assert.ThrowsAsync<UpdateProblem>(() => w.Check())).Message); }
        foreach (var junk in new[] { "<html>", "[]", "{}", "{\"tag_name\":5}" }) { var b = Encoding.UTF8.GetBytes(junk); using var s = new Stand(_ => (200, b, b.Length)); using var w = new Updates(s.Url); Assert.Contains("as expected", (await Assert.ThrowsAsync<UpdateProblem>(() => w.Check())).Message); }
        var huge = new byte[3 << 20]; using (var s = new Stand(_ => (200, huge, huge.Length))) { using var w = new Updates(s.Url); Assert.Contains("as expected", (await Assert.ThrowsAsync<UpdateProblem>(() => w.Check())).Message); }
        string gone; using (var s = Github()) gone = s.Url; using var z = new Updates(gone); Assert.Contains("connection", (await Assert.ThrowsAsync<UpdateProblem>(() => z.Check())).Message);
    }
}
