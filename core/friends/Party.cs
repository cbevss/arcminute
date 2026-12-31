using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using Arcminute.Core.Audio;
using Arcminute.Core.Learn;

namespace Arcminute.Core.Friends;

/// <summary>Moves messages over one connection on background tasks. The rest of the program only looks at queues, so a slow network never holds up a frame.</summary>
public sealed class Pipe : IDisposable
{
    const int MaxWaiting = 60 << 20; readonly Wire w; readonly CancellationTokenSource stop = new(); readonly Channel<byte[]> send = Channel.CreateUnbounded<byte[]>(new() { SingleReader = true }); long inBytes, outBytes; int closing; public readonly ConcurrentQueue<(Msg M, byte[] Blob, int Size)> In = new(); volatile string? closed; public string? Closed => closed; long heard = Stopwatch.GetTimestamp(); public double Silent => Stopwatch.GetElapsedTime(Interlocked.Read(ref heard)).TotalSeconds;
    public Pipe(Wire wire) { w = wire; w.Limit = Wire.MaxFrame; w.Moved = () => Interlocked.Exchange(ref heard, Stopwatch.GetTimestamp()); _ = Reader(); _ = Writer(); }
    async Task Reader()
    {
        double allowance = 600; long last = Stopwatch.GetTimestamp(); try { while (true) { var (m, b) = await w.Read(stop.Token).ConfigureAwait(false); long now = Stopwatch.GetTimestamp(); allowance = Math.Min(600, allowance + Stopwatch.GetElapsedTime(last, now).TotalSeconds * 200) - 1; last = now; if (allowance < 0) throw new InvalidDataException("Too many messages at once."); int size = 400 + w.Text * 25 + b.Length; Interlocked.Add(ref inBytes, size); In.Enqueue((m, b, size)); while (Interlocked.Read(ref inBytes) > MaxWaiting) await Task.Delay(25, stop.Token).ConfigureAwait(false); } } catch (Exception e) { End(e); }
    }
    async Task Writer() { try { await foreach (var b in send.Reader.ReadAllAsync(stop.Token).ConfigureAwait(false)) { if (b.Length == 0) { End(null); return; } await w.Send(b, stop.Token).ConfigureAwait(false); Interlocked.Add(ref outBytes, -b.Length); } } catch (Exception e) { End(e); } }
    public bool Take(out Msg m, out byte[] blob) { if (In.TryDequeue(out var x)) { (m, blob, int size) = x; Interlocked.Add(ref inBytes, -size); return true; } m = null!; blob = Array.Empty<byte>(); return false; }
    public void Send(Msg m, byte[]? blob = null) => Send(Wire.Pack(m, blob)); public void Send(byte[] packed) { if (closed != null || packed.Length > Wire.MaxFrame) return; if (Interlocked.Add(ref outBytes, packed.Length) > MaxWaiting) { End(new IOException("The connection is too slow.")); return; } send.Writer.TryWrite(packed); }
    /// <summary>Closes once everything that was already sent is on its way, and in any case soon, because the other side may have stopped reading.</summary>
    public void Finish() { send.Writer.TryWrite(Array.Empty<byte>()); _ = Task.Delay(1500).ContinueWith(_ => Dispose()); }
    void End(Exception? e) { closed ??= e switch { null => "", InvalidDataException x => x.Message, EndOfStreamException => "The other side closed the connection.", _ => "The connection was lost." }; if (Interlocked.Exchange(ref closing, 1) == 0) { stop.Cancel(); w.Dispose(); } }
    public void Dispose() => End(null);
}

/// <summary>What one player did in a round.</summary>
public sealed record RoundDone(double Points, double Score, bool Pad, byte[]? Replay);

/// <summary>
/// A room as one player sees it, whether that player hosts it or has joined. Nothing in here opens a port or connects until Host.Open or Guest.Join is called.
/// Pump has to be called regularly from one thread, and everything is raised on that thread.
/// </summary>
public abstract class Party : IDisposable
{
    protected readonly Func<SiegeLibrary> Lib; protected readonly FriendStore Store; protected readonly Dictionary<int, PlayItem> Items = new(); /// <summary>What was played in a round of this match.</summary>
    public PlayItem? Item(int round) => Items.GetValueOrDefault(round); int recorded = -1; bool overSeen; static readonly Stopwatch clock = Stopwatch.StartNew(); public static double Now => clock.Elapsed.TotalSeconds;
    protected Party(FriendStore s, Func<SiegeLibrary> lib) { Store = s; Lib = lib; }
    public RoomState S { get; protected set; } = new(); public int My { get; protected set; } public Seat? Mine => S.Seat(My); public abstract bool IsHost { get; } /// <summary>Why the room is closed, or nothing while it is open.</summary>
    public string? Closed { get; protected set; }
    public Action? Changed; public Action<PlayItem, int>? Began; public Action<string>? Said; /// <summary>A replay that was asked for. Nothing when it is no longer there.</summary>
    public Action<int, int, byte[]?>? GotReplay; public readonly Dictionary<int, (Step Step, double At)> Steps = new();
    public abstract void Pump(double now); public abstract void Ready(bool on); public abstract void Team(int t); public abstract void Progress(int round, int done, int of, double live); public abstract void Result(int round, RoundDone r); public abstract void AskReplay(int seat, int round); public abstract void Walk(Step s); public abstract void Dispose();
    protected static string Version => Brand.Version + "/" + Core.Replay.Engine + "/" + AudioSim.Version;
    /// <summary>Saves the others' scores once a round is over, and the match once it is over.</summary>
    protected void Note()
    {
        if (S.Stage == Stage.Lobby || S.Stage == Stage.Round && S.Round == 0) { recorded = -1; overSeen = false; } if (S.Stage is Stage.Table or Stage.Over && S.Round > recorded && S.Round >= 0) { recorded = S.Round; var l = new List<BoardEntry>(); foreach (var s in S.Seats.Where(s => s.In && s.N != My)) if (Entry(s, S.Round, IsHost && s.Checks.Count > S.Round && s.Checks[S.Round] == Seen.ByHost ? Seen.Here : null) is { } e) l.Add(e); if (l.Count > 0) Store.Take(l); }
        if (S.Stage == Stage.Over && !overSeen) { overSeen = true; if (Mine is { In: true }) Store.AddMatch(new() { When = DateTime.UtcNow.ToString("o"), Mode = S.Setup.Mode, Items = S.Played.ToList(), Outcome = S.Outcome, Lines = S.Standing().Select(x => new MatchLine { Name = x.Seat.Name, Mine = x.Seat.N == My, Team = x.Seat.Team, Total = x.Seat.Total, Place = x.Place }).ToList() }); }
    }
    protected BoardEntry? Entry(Seat s, int round, Seen? seen)
    {
        if (!Items.TryGetValue(round, out var i) || s.Scores.Count <= round || s.Scores[round] <= 0) return null; var input = s.Pad ? "pad" : "mouse"; var k = BoardKey.Of(i, input); if (k == null) return null; return new() { Board = k.ToString(), Who = s.Who, Name = s.Name, Score = Math.Min(k.Top, s.Scores[round]), When = DateTime.UtcNow.ToString("o"), Seen = seen ?? s.Checks[round], Title = i.Aim?.Custom != null || i.Ear?.Scene != null ? i.Title(Lib()) : "" };
    }
    /// <summary>Scores are taken only from people who are in the room, and only as their own.</summary>
    int welcome = 30_000; /// <summary>One message holds only so much, so long lists are split.</summary>
    protected static IEnumerable<Msg> Lists(List<BoardEntry> l) => l.Chunk(1000).Select(c => new Msg { K = "scores", Scores = c.ToList() });
    protected int TakeScores(IEnumerable<BoardEntry> l, Func<string, bool> allowed) { var ok = l.Take(Math.Min(welcome, FriendStore.MaxEach)).Where(e => e != null && e.Who != null && allowed(e.Who)).ToList(); welcome -= ok.Count; foreach (var e in ok) e.Seen = Seen.No; return Store.Take(ok); }
}

/// <summary>The player whose computer runs the room.</summary>
public sealed class Host : Party
{
    sealed class Peer { public required Pipe Pipe; public required int N; public required string Who; public List<BoardEntry> Scores = new(); public double PingAt; public long Stamp; public int Given, Asked; }
    readonly MatchRoom room; readonly TcpListener listener; readonly CancellationTokenSource stop = new(); readonly ConcurrentQueue<(Pipe Pipe, Msg Hello)> joins = new(); readonly ConcurrentQueue<(int N, int Round, Verdict V)> verdicts = new(); readonly SemaphoreSlim doors = new(16), judges = new(2); const int Knocks = 4; readonly ConcurrentDictionary<IPAddress, int> knocking = new(); readonly List<Peer> peers = new(); readonly HashSet<string> barred = new(); readonly Dictionary<(int N, int Round), byte[]> replays = new(); readonly List<BoardEntry> own; double sentAt; bool setupSent; int match;
    public readonly Invite Invite; public override bool IsHost => true; public int Port { get; }
    /// <summary>Opens a room. From here on this computer listens for friends on one port until the room is closed.</summary>
    /// <param name="own">This player's best scores, or an empty list when they are not to be shared.</param>
    /// <param name="only">Listen on one address only, which the tests use to stay on this computer.</param>
    public static Host Open(FriendStore s, Func<SiegeLibrary> lib, List<BoardEntry> own, Func<ulong> seed, IPAddress? only = null, IEnumerable<IPAddress>? extra = null)
    {
        for (int i = 0; ; i++) { var l = new TcpListener(only ?? IPAddress.Any, i < 10 ? Math.Min(65535, s.Me.Port + i) : 0) { ExclusiveAddressUse = true }; try { l.Start(16); return new(s, lib, own, seed, l, only, extra); } catch (SocketException e) { l.Dispose(); if (i >= 10) throw new IOException("Windows did not allow Arcminute to open a room: " + e.Message, e); } }
    }
    Host(FriendStore s, Func<SiegeLibrary> lib, List<BoardEntry> own, Func<ulong> seed, TcpListener l, IPAddress? only, IEnumerable<IPAddress>? extra) : base(s, lib)
    {
        this.own = own; listener = l; Port = ((IPEndPoint)l.LocalEndpoint).Port; var at = (extra ?? Array.Empty<IPAddress>()).Concat(only != null ? new[] { only } : Invite.Mine()).Distinct().Take(Invite.MaxPlaces).ToList(); Invite = new() { Port = Port, Places = at }; room = new MatchRoom(lib(), seed); S = room.S; var (seat, _) = room.Join(s.Me.Who, FriendStore.CleanName(s.Me.Name), true); My = seat!.N; seat.Ready = true; room.Began = (i, r) => { if (r == 0) { match++; replays.Clear(); Items.Clear(); } Items[r] = i; State(); All(new Msg { K = "go", Item = i, Round = r }); if (Mine is { Playing: true }) Began?.Invoke(i, r); }; _ = Listen();
    }
    /// <summary>The same room with another address in front, for example once the router told its public one.</summary>
    public Invite With(IPAddress outside) => new() { Port = Port, Secret = Invite.Secret, Places = Invite.Places.Prepend(outside).Distinct().Take(Invite.MaxPlaces).ToList() }; public Invite With(IPAddress outside, int port) => new() { Port = port, Secret = Invite.Secret, Places = With(outside).Places };
    async Task Listen()
    {
        while (!stop.IsCancellationRequested) { try { var c = await listener.AcceptTcpClientAsync(stop.Token).ConfigureAwait(false); var from = (c.Client.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.None; if (knocking.GetValueOrDefault(from) >= Knocks || !doors.Wait(0)) { c.Dispose(); continue; } knocking.AddOrUpdate(from, 1, (_, n) => n + 1); _ = Greet(c, from); } catch (Exception e) when (e is SocketException) { await Task.Delay(100).ConfigureAwait(false); } catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException or InvalidOperationException) { return; } }
    }
    async Task Greet(TcpClient c, IPAddress from)
    {
        try { using var t = CancellationTokenSource.CreateLinkedTokenSource(stop.Token); t.CancelAfter(2500); c.NoDelay = true; var w = await Wire.Accept(c.GetStream(), Invite.Secret, t.Token).ConfigureAwait(false); t.CancelAfter(6000); var (m, proof) = await w.Read(t.Token).ConfigureAwait(false); if (m.K != "hello") throw new InvalidDataException("no greeting"); if (!Ident.Check(m.Who, m.Text, proof, w.Session)) m.Who = ""; joins.Enqueue((new Pipe(w), m)); } catch (Exception) { c.Dispose(); } finally { doors.Release(); if (knocking.AddOrUpdate(from, 0, (_, n) => n - 1) <= 0) knocking.TryRemove(new(from, 0)); }
    }
    void All(Msg m, byte[]? blob = null, int but = -1) { if (peers.Count == 0) return; var b = Wire.Pack(m, blob); foreach (var p in peers) if (p.N != but) p.Pipe.Send(b); }
    static Msg Refuse(string why) => new() { K = "no", Text = why };
    Msg Light() => new() { K = "state", State = new() { Stage = S.Stage, Round = S.Round, Rounds = S.Rounds, Seats = S.Seats, Left = S.Left, Outcome = S.Outcome, Played = S.Played, Setup = new() { Mode = S.Setup.Mode, Goal = S.Setup.Goal, Map = S.Setup.Map } } }; Msg Full() => new() { K = "setup", State = new() { Setup = S.Setup } };
    void State() { if (!setupSent) { setupSent = true; All(Full()); } All(Light()); room.Dirty = false; sentAt = Now; }
    public override void Pump(double now)
    {
        if (Closed != null) return; while (joins.TryDequeue(out var j)) Welcome(j.Pipe, j.Hello);
        foreach (var p in peers.ToList())
        {
            try { for (int i = 0; i < 100 && p.Pipe.Take(out var m, out var blob); i++) Handle(p, m, blob, now); } catch (Exception e) when (e is NullReferenceException or InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException) { Remove(p, "sent something that could not be read"); continue; }
            if (!peers.Contains(p)) continue; if (p.Pipe.Closed != null) { Remove(p, "left"); continue; } if (p.Pipe.Silent > 15) { Remove(p, "lost the connection"); continue; } if (now - p.PingAt > 2) { p.PingAt = now; p.Pipe.Send(new Msg { K = "ping", Stamp = p.Stamp = Stopwatch.GetTimestamp() }); }
        }
        while (verdicts.TryDequeue(out var v)) if (v.Round >> 8 == match) { room.Checked(v.N, v.Round & 255, v.V); if (!v.V.Ok) replays.Remove((v.N, v.Round & 255)); } room.Tick(now); Note(); if (room.Dirty && now - sentAt > .1) { State(); Changed?.Invoke(); }
    }
    void Welcome(Pipe pipe, Msg h)
    {
        string? no = h.App != Version ? $"The host has Arcminute {Brand.Version}, you have {FriendStore.Clean(h.App?.Split('/')[0], 12)}. Both need the same version." : !FriendStore.IsWho(h.Who) ? "The greeting was not valid." : barred.Contains(h.Who) ? "The host removed you from this room." : null; Seat? seat = null; if (no == null) { (seat, var why) = room.Join(h.Who, h.Name); if (seat == null) no = why; } if (no != null) { pipe.Send(Refuse(no)); pipe.Finish(); return; }
        var p = new Peer { Pipe = pipe, N = seat!.N, Who = h.Who }; pipe.Send(new Msg { K = "welcome", N = p.N }); pipe.Send(Full()); pipe.Send(Light()); foreach (var l in Lists(own)) pipe.Send(l); foreach (var q in peers) foreach (var l in Lists(q.Scores)) pipe.Send(l); foreach (var (n, st) in Steps) pipe.Send(new Msg { K = "step", N = n, Step = st.Step }); peers.Add(p); Said?.Invoke($"{seat.Name} joined"); Changed?.Invoke();
    }
    void Handle(Peer p, Msg m, byte[] blob, double now)
    {
        switch (m.K)
        {
            case "pong": if (m.Stamp == p.Stamp && m.Stamp != 0) room.Ping(p.N, (int)Math.Clamp(Stopwatch.GetElapsedTime(m.Stamp).TotalMilliseconds, 0, 9999)); break; case "ready": room.Ready(p.N, m.On); break; case "need": room.Need(p.N, m.Text); break; case "team": room.Team(p.N, m.N); break; case "bye": Remove(p, "left"); break;
            case "live": room.Progress(p.N, m.Round, m.Done, m.Of, m.Live); break;
            case "done":
                {
                    if (!Items.TryGetValue(m.Round, out var item)) break; bool proof = blob.Length > 0 && blob.Length <= ScoreCheck.MaxBytes && item.Kind != "quiz"; if (S.Seat(p.N) is { } s && s.Playing && !s.Finished) s.Pad = m.On; if (!room.Result(p.N, m.Round, m.Points, m.Score, proof, item.Kind == "quiz" ? "Questions cannot be checked" : proof ? "" : "No replay was sent") || !proof) break; Keep(p.N, m.Round, blob); int n = p.N, tag = match << 8 | m.Round; _ = Task.Run(async () => { await judges.WaitAsync().ConfigureAwait(false); try { verdicts.Enqueue((n, tag, ScoreCheck.Round(blob, item))); } finally { judges.Release(); } }); break;
                }
            case "scores": { if (p.Given >= FriendStore.MaxEach || m.Scores == null) break; var l = m.Scores.Take(FriendStore.MaxEach - p.Given).Where(e => e != null && e.Who == p.Who && e.Check() == null).ToList(); p.Given += Math.Max(500, m.Scores.Count); if (l.Count == 0) break; foreach (var e in l) e.Seen = Seen.No; p.Scores.AddRange(l); State(); foreach (var x in Lists(l)) All(x, null, p.N); TakeScores(l.Select(Json.Clone), w => w == p.Who); break; }
            case "want": if (p.Asked++ < 400) p.Pipe.Send(new Msg { K = "replay", N = m.N, Round = m.Round }, replays.GetValueOrDefault((m.N, m.Round))); break; case "step": if (m.Step is { Ok: true } st) { Steps[p.N] = (st, now); All(new Msg { K = "step", N = p.N, Step = st }, null, p.N); } break;
        }
    }
    void Keep(int n, int round, byte[] b) { replays[(n, round)] = b; while (replays.Sum(x => (long)x.Value.Length) > 160 << 20) replays.Remove(replays.Keys.First()); }
    void Remove(Peer p, string how) { peers.Remove(p); p.Pipe.Dispose(); var name = S.Seat(p.N)?.Name ?? "A player"; Steps.Remove(p.N); room.Drop(p.N); All(new Msg { K = "gone", N = p.N, Text = $"{name} {how}" }); Said?.Invoke($"{name} {how}"); Changed?.Invoke(); }
    /// <summary>Removes a player, who cannot come back with this room's code.</summary>
    public void Kick(int n) { if (peers.Find(p => p.N == n) is not { } p) return; barred.Add(p.Who); p.Pipe.Send(new Msg { K = "bye", Text = "The host removed you from this room." }); p.Pipe.Finish(); peers.Remove(p); var name = S.Seat(n)?.Name; Steps.Remove(n); room.Drop(n); All(new Msg { K = "gone", N = n, Text = $"{name} was removed" }); Changed?.Invoke(); }
    public void Set(RoomSetup s) { room.Set(s); setupSent = false; room.Need(My, s.Problem(Lib()) ?? ""); room.Ready(My, true); State(); Changed?.Invoke(); }
    public string? Blocked => room.Blocked(); public string? Start() { var why = room.Start(Now); if (why == null && S.Setup.Mode == "walk") { State(); All(new Msg { K = "walk", Text = S.Setup.Map }); } Changed?.Invoke(); return why; }
    public void Next() { room.Skip(Now); Changed?.Invoke(); } public void Stop() { room.Stop(); room.Ready(My, true); State(); Changed?.Invoke(); }
    public override void Ready(bool on) => room.Ready(My, on); public override void Team(int t) { room.Team(My, t); Changed?.Invoke(); } public void Team(int n, int t) { room.Team(n, t); Changed?.Invoke(); } public override void Progress(int round, int done, int of, double live) => room.Progress(My, round, done, of, live);
    public override void Result(int round, RoundDone r) { if (Mine is { } s) s.Pad = r.Pad; if (room.Result(My, round, r.Points, r.Score, false) && r.Replay is { Length: <= ScoreCheck.MaxBytes } b) Keep(My, round, b); }
    public override void AskReplay(int seat, int round) => GotReplay?.Invoke(seat, round, replays.GetValueOrDefault((seat, round))); public override void Walk(Step s) { if (!s.Ok) return; Steps[My] = (s, Now); All(new Msg { K = "step", N = My, Step = s }); }
    public override void Dispose() { if (Closed != null) return; Closed = "You closed the room."; stop.Cancel(); listener.Dispose(); foreach (var p in peers) { p.Pipe.Send(new Msg { K = "bye", Text = "The host closed the room." }); p.Pipe.Finish(); } peers.Clear(); while (joins.TryDequeue(out var j)) j.Pipe.Dispose(); }
}

/// <summary>A player who joined with an invite code.</summary>
public sealed class Guest : Party
{
    readonly Pipe pipe; readonly ConcurrentQueue<(int N, int Round, Verdict V)> verdicts = new(); readonly Dictionary<(int, int), bool> asked = new(); int match; RoomSetup setup = new(); double beat; readonly List<(int N, int Round, byte[]? B)> shown = new(); public Action<string>? Walked; public override bool IsHost => false;
    Guest(FriendStore s, Func<SiegeLibrary> lib, Pipe p) : base(s, lib) { pipe = p; }
    /// <summary>Tries every address in the invite at the same time and uses the first that answers with the right proof.</summary>
    public static async Task<Guest> Join(FriendStore s, Func<SiegeLibrary> lib, Invite inv, List<BoardEntry> own, CancellationToken cancel = default)
    {
        using var t = CancellationTokenSource.CreateLinkedTokenSource(cancel); t.CancelAfter(9000); var tries = inv.Places.Select(a => Knock(a, inv, t.Token)).ToList(); Exception? why = null; Wire? wire = null; while (tries.Count > 0 && wire == null) { var d = await Task.WhenAny(tries).ConfigureAwait(false); tries.Remove(d); try { wire = await d.ConfigureAwait(false); } catch (Exception e) { if (why is not InvalidDataException) why = e; } }
        foreach (var o in tries) _ = o.ContinueWith(x => { if (x.IsCompletedSuccessfully) x.Result.Dispose(); else _ = x.Exception; }, TaskScheduler.Default); cancel.ThrowIfCancellationRequested(); if (wire == null) throw new IOException(why is InvalidDataException ? why.Message : "No answer from the host. The room may be closed, or a firewall or router is in the way.");
        try { var (pub, proof) = Ident.Sign(s.Me.Key, wire.Session); await wire.Send(Wire.Pack(new() { K = "hello", Who = s.Me.Who, Name = FriendStore.CleanName(s.Me.Name), App = Version, Text = pub }, proof), t.Token).ConfigureAwait(false); var (m, _) = await wire.Read(t.Token).ConfigureAwait(false); if (m.K == "no") throw new InvalidDataException(FriendStore.Clean(m.Text, 200)); if (m.K != "welcome") throw new InvalidDataException("The host answered in a way this version does not know."); var g = new Guest(s, lib, new Pipe(wire)) { My = m.N }; foreach (var l in Lists(own)) g.pipe.Send(l); return g; }
        catch (Exception e) { wire.Dispose(); throw e is InvalidDataException ? new IOException(e.Message, e) : e is IOException or EndOfStreamException or OperationCanceledException ? new IOException("The host did not answer in time.", e) : e; }
    }
    static async Task<Wire> Knock(IPAddress a, Invite inv, CancellationToken c) { var k = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true }; try { await k.ConnectAsync(a, inv.Port, c).ConfigureAwait(false); return await Wire.Join(k.GetStream(), inv.Secret, c).ConfigureAwait(false); } catch { k.Dispose(); throw; } }
    void Gone(string why) { if (Closed != null) return; Closed = why; pipe.Dispose(); Changed?.Invoke(); }
    public override void Pump(double now)
    {
        if (Closed != null) return; bool changed = false; try { for (int i = 0; i < 200 && Closed == null && pipe.Take(out var m, out var blob); i++) changed |= Handle(m, blob, now); } catch (Exception e) when (e is NullReferenceException or InvalidDataException or ArgumentException or InvalidOperationException or KeyNotFoundException) { Gone("The host sent something that could not be read."); return; }
        // Said without being asked, because the host's questions may be waiting behind a long replay
        if (now - beat > 3) { beat = now; pipe.Send(new Msg { K = "beat" }); } if (shown.Count > 0) { var l = shown.ToList(); shown.Clear(); foreach (var (n, r, b) in l) GotReplay?.Invoke(n, r, b); }
        while (verdicts.TryDequeue(out var v)) if (v.Round >> 8 == match && S.Seat(v.N) is { } s && v.V.Ok && Entry(s, v.Round & 255, Seen.Here) is { } en && Math.Abs(en.Score - v.V.Score) < .51) Store.Take(new[] { en }); if (Closed != null) return; if (pipe.Closed is { } end) { Gone(end is "" or "The other side closed the connection." ? "The connection to the host ended." : end); return; } if (pipe.Silent > 15) { Gone("The connection to the host was lost."); return; } if (changed) Changed?.Invoke();
    }
    bool Handle(Msg m, byte[] blob, double now)
    {
        switch (m.K)
        {
            case "ping": pipe.Send(new Msg { K = "pong", Stamp = m.Stamp }); return false; case "bye": Gone(FriendStore.Clean(m.Text, 200)); return false; case "gone": Steps.Remove(m.N); Said?.Invoke(FriendStore.Clean(m.Text, 120)); return true;
            case "setup": { setup = m.State!.Setup; if (setup.Items.Count > RoomSetup.MaxItems || setup.Mode == null) throw new InvalidDataException(); var need = setup.Problem(Lib()); S.Setup = setup; pipe.Send(new Msg { K = "need", Text = need ?? "" }); return true; }
            case "state": { var s = m.State!; s.Tidy(); s.Setup = setup; s.Now = s.Stage == Stage.Round ? Items.GetValueOrDefault(s.Round) : null; S = s; Note(); Audit(); return true; }
            case "go": { var i = m.Item!; if (m.Round is < 0 or > 200) throw new InvalidDataException(); if (m.Round == 0) { match++; Items.Clear(); asked.Clear(); } if (i.Problem(Lib()) is { } why) { Said?.Invoke(why); return true; } Items[m.Round] = i; S.Now = i; if (Mine is { Playing: true }) Began?.Invoke(i, m.Round); return true; }
            case "walk": if (EnvLibrary.Find(m.Text) is { Map: not null }) Walked?.Invoke(m.Text); return false; case "step": if (m.Step is { Ok: true } st && S.Seat(m.N) != null && m.N != My) { st.Room = FriendStore.Clean(st.Room, 60); Steps[m.N] = (st, now); } return false;
            case "scores": if (m.Scores != null) TakeScores(m.Scores, w => S.Seats.Any(x => x.Who == w && x.N != My)); return true;
            case "replay": { var b = blob.Length is > 0 and <= ScoreCheck.MaxBytes ? blob : null; if (asked.Remove((m.N, m.Round), out bool show)) { if (show) shown.Add((m.N, m.Round, b)); if (b != null && Items.TryGetValue(m.Round, out var item)) { int tag = match << 8 | m.Round, n = m.N; _ = Task.Run(() => verdicts.Enqueue((n, tag, ScoreCheck.Round(b, item)))); } } return false; }
        }
        return false;
    }
    /// <summary>The host checks everybody's replay, so the guests check the host's.</summary>
    void Audit() { if (S.Stage is not (Stage.Table or Stage.Over) || !Items.TryGetValue(S.Round, out var i) || i.Kind == "quiz") return; foreach (var s in S.Seats) if (s.Host && s.N != My && s.Scores.Count > S.Round && s.Scores[S.Round] > 0 && !audited.Contains((match, S.Round))) { audited.Add((match, S.Round)); asked.TryAdd((s.N, S.Round), false); pipe.Send(new Msg { K = "want", N = s.N, Round = S.Round }); } }
    readonly HashSet<(int, int)> audited = new();
    public override void Ready(bool on) => pipe.Send(new Msg { K = "ready", On = on }); public override void Team(int t) => pipe.Send(new Msg { K = "team", N = t }); public override void Progress(int round, int done, int of, double live) => pipe.Send(new Msg { K = "live", Round = round, Done = done, Of = of, Live = double.IsFinite(live) ? live : 0 });
    public override void Result(int round, RoundDone r) => pipe.Send(new Msg { K = "done", Round = round, Points = r.Points, Score = r.Score, On = r.Pad }, r.Replay is { Length: <= ScoreCheck.MaxBytes } b ? b : null); public override void AskReplay(int seat, int round) { asked[(seat, round)] = true; pipe.Send(new Msg { K = "want", N = seat, Round = round }); } public override void Walk(Step s) { if (s.Ok) pipe.Send(new Msg { K = "step", Step = s }); }
    public override void Dispose() { if (Closed != null) return; Closed = "You left the room."; pipe.Send(new Msg { K = "bye" }); pipe.Finish(); }
}
