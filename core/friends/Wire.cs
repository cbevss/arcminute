using System.Buffers.Binary;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Arcminute.Core.Friends;

/// <summary>
/// What a friend needs to join: where the host is and a random secret made for this room. The secret never travels over the network. It proves that a guest was invited and
/// makes the keys everything is encrypted with.
/// </summary>
public sealed class Invite
{
    const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ"; public const int MaxPlaces = 3, SecretBytes = 12; public byte[] Secret { get; init; } = RandomNumberGenerator.GetBytes(SecretBytes); public int Port { get; init; } public List<IPAddress> Places { get; init; } = new();
    static byte Sum(ReadOnlySpan<byte> b) => SHA256.HashData(b)[0];
    /// <summary>The code to send. Letters that look like digits are never used, and one part checks the rest for typing mistakes.</summary>
    public string Code
    {
        get
        {
            var b = new List<byte> { (byte)(1 << 4 | Places.Count) }; foreach (var p in Places) b.AddRange(p.GetAddressBytes()); b.Add((byte)(Port >> 8)); b.Add((byte)Port); b.AddRange(Secret); b.Add(Sum(b.ToArray())); var o = new StringBuilder(); int bits = 0, n = 0, c = 0; foreach (var x in b) { bits = bits << 8 | x; n += 8; while (n >= 5) { Put(bits >> (n - 5) & 31); n -= 5; bits &= (1 << n) - 1; } } if (n > 0) Put(bits << (5 - n) & 31); return o.ToString(); void Put(int v) { if (c > 0 && c % 5 == 0) o.Append('-'); o.Append(Letters[v]); c++; }
        }
    }
    public static Invite Parse(string text)
    {
        var bad = new InvalidDataException("This is not a complete invite code. Copy the whole code and paste it again."); if (text.Length > 400) throw bad; var b = new List<byte>(); int bits = 0, n = 0; foreach (char raw in text.ToUpperInvariant()) { char ch = raw switch { 'O' => '0', 'I' or 'L' => '1', _ => raw }; if (ch is '-' or ' ' or '\n' or '\r' or '\t') continue; int v = Letters.IndexOf(ch); if (v < 0) throw bad; bits = bits << 5 | v; n += 5; if (n >= 8) { b.Add((byte)(bits >> (n - 8))); n -= 8; bits &= (1 << n) - 1; } }
        if (b.Count < 1) throw bad; if (b[0] >> 4 != 1) throw new InvalidDataException("This code was made by a different version of Arcminute, or it is not an invite code."); int k = b[0] & 15; if (k is < 1 or > MaxPlaces || b.Count != 1 + k * 4 + 2 + SecretBytes + 1 || bits != 0 || Sum(b.Take(b.Count - 1).ToArray()) != b[^1]) throw bad; var a = b.ToArray(); int port = a[1 + k * 4] << 8 | a[2 + k * 4]; if (port == 0) throw bad; return new() { Places = Enumerable.Range(0, k).Select(i => new IPAddress(a.AsSpan(1 + i * 4, 4))).ToList(), Port = port, Secret = a[(3 + k * 4)..(3 + k * 4 + SecretBytes)] };
    }
    /// <summary>The addresses of this computer that others may reach, with the one that leads to the router first. Virtual private networks count, because friends often use one.</summary>
    public static List<IPAddress> Mine()
    {
        var l = new List<(int Rank, IPAddress A)>(); try { foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; var p = n.GetIPProperties(); bool gate = p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)); foreach (var u in p.UnicastAddresses) if (u.Address.AddressFamily == AddressFamily.InterNetwork) { var b = u.Address.GetAddressBytes(); if (b[0] == 169 && b[1] == 254) continue; bool inner = n.Description.Contains("Virtual", StringComparison.OrdinalIgnoreCase) || n.Description.Contains("Hyper-V", StringComparison.OrdinalIgnoreCase); l.Add((gate ? 0 : inner ? 2 : 1, u.Address)); } } } catch (NetworkInformationException) { } return l.OrderBy(x => x.Rank).Select(x => x.A).Distinct().ToList();
    }
}

/// <summary>Where a player stands in a walk through a map, and the place they point at.</summary>
public sealed class Step { public string Map { get; set; } = ""; public double X { get; set; } public double Y { get; set; } public double Z { get; set; } public double Yaw { get; set; } public double Pitch { get; set; } public double Low { get; set; } public double[]? Mark { get; set; } public string Room { get; set; } = ""; public bool Ok => new[] { X, Y, Z, Yaw, Pitch, Low }.All(v => double.IsFinite(v) && Math.Abs(v) < 100_000) && (Mark == null || Mark.Length == 3 && Mark.All(v => double.IsFinite(v) && Math.Abs(v) < 10_000)) && Room.Length <= 60 && Map.Length <= 80; }

/// <summary>
/// Proof of who a player is. Everybody has a key pair, and the public number that names a player comes from the public key. Joining signs the random numbers of the connection,
/// so knowing somebody's number is not enough to take their place.
/// </summary>
public static class Ident
{
    static readonly byte[] label = "arcminute join 1"u8.ToArray();
    public static string New() { using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256); return Convert.ToBase64String(k.ExportPkcs8PrivateKey()); }
    static ECDsa Open(string key) { var k = ECDsa.Create(); try { k.ImportPkcs8PrivateKey(Convert.FromBase64String(key), out _); return k; } catch { k.Dispose(); throw; } }
    static string Name(byte[] pub) => Convert.ToHexString(SHA256.HashData(pub))[..32].ToLowerInvariant();
    /// <summary>The number that belongs to a private key, or nothing when the key is not valid.</summary>
    public static string? Who(string key) { try { using var k = Open(key); return Name(k.ExportSubjectPublicKeyInfo()); } catch (Exception e) when (e is CryptographicException or FormatException) { return null; } }
    public static (string Public, byte[] Proof) Sign(string key, byte[] session) { using var k = Open(key); return (Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()), k.SignData(label.Concat(session).ToArray(), HashAlgorithmName.SHA256)); }
    public static bool Check(string who, string pub, byte[] proof, byte[] session) { try { var b = Convert.FromBase64String(pub); if (Name(b) != who) return false; using var k = ECDsa.Create(); k.ImportSubjectPublicKeyInfo(b, out _); return k.VerifyData(label.Concat(session).ToArray(), proof, HashAlgorithmName.SHA256); } catch (Exception e) when (e is CryptographicException or FormatException) { return false; } }
}

/// <summary>Everything that travels between two copies of Arcminute. K says what kind of message it is and which of the other fields are used.</summary>
public sealed class Msg
{
    /// <summary>Goes up whenever messages change.</summary>
    public const int Proto = 2; public string K { get; set; } = ""; public int N { get; set; } public int Round { get; set; } public bool On { get; set; } public string Text { get; set; } = ""; public string Who { get; set; } = ""; public string Name { get; set; } = ""; public string App { get; set; } = ""; public int P { get; set; } public int Done { get; set; } public int Of { get; set; } public double Live { get; set; } public double Points { get; set; } public double Score { get; set; } public long Stamp { get; set; } public RoomState? State { get; set; } public PlayItem? Item { get; set; } public List<BoardEntry>? Scores { get; set; } public Step? Step { get; set; }
}

/// <summary>
/// One encrypted connection. Both sides prove that they know the room's secret before either says anything, then every message is sealed with AES-GCM under keys made for this
/// connection only. Changed, repeated, reordered or cut messages do not open, and end the connection.
/// </summary>
public sealed class Wire : IDisposable
{
    const int Head = 4 + 1 + 16, Tag = 16; static readonly byte[] magic = "ARCF"u8.ToArray(); public const int MaxFrame = 14 << 20, MaxFirst = 8 << 10, MaxText = 2 << 20; /// <summary>The random numbers of both sides, which make this connection different from every other.</summary>
    public readonly byte[] Session; /// <summary>Length of the text in the last message.</summary>
    public int Text { get; private set; } /// <summary>Called whenever a part of a message arrives, so a long one does not look like silence.</summary>
    public Action? Moved; readonly Stream s; readonly AesGcm seal, open; ulong sent, got; public int Limit = MaxFirst;
    Wire(Stream st, byte[] key, bool host, byte[] session) { s = st; Session = session; byte[] a = key[..32], b = key[32..]; seal = new(host ? a : b, Tag); open = new(host ? b : a, Tag); }
    static byte[] Proof_(byte[] secret, string side, params byte[][] parts) { using var h = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, secret); h.AppendData(Encoding.ASCII.GetBytes(side)); foreach (var p in parts) h.AppendData(p); return h.GetHashAndReset(); }
    static async Task<byte[]> Take(Stream s, int n, CancellationToken c, Action? moved = null) { var b = new byte[n]; for (int at = 0; at < n;) { int k = await s.ReadAsync(b.AsMemory(at), c); if (k == 0) throw new EndOfStreamException(); at += k; moved?.Invoke(); } return b; }
    public static async Task<Wire> Join(Stream s, byte[] secret, CancellationToken c)
    {
        var mine = RandomNumberGenerator.GetBytes(16); await s.WriteAsync(magic.Append((byte)Msg.Proto).Concat(mine).Concat(Proof_(secret, "guest", mine)).ToArray(), c); var h = await Take(s, Head + 32, c); if (!h.AsSpan(0, 4).SequenceEqual(magic)) throw new InvalidDataException("This is not an Arcminute room."); if (h[4] != Msg.Proto) throw new InvalidDataException("The host has a different version of Arcminute."); var theirs = h[5..Head]; if (!CryptographicOperations.FixedTimeEquals(h.AsSpan(Head), Proof_(secret, "host", mine, theirs))) throw new InvalidDataException("The invite code does not belong to this room."); return new(s, Keys(secret, mine, theirs), false, mine.Concat(theirs).ToArray());
    }
    /// <summary>Answers somebody who connected. Without the right proof nothing is sent back, except the version number to another version of Arcminute.</summary>
    public static async Task<Wire> Accept(Stream s, byte[] secret, CancellationToken c)
    {
        var h = await Take(s, Head + 32, c); if (!h.AsSpan(0, 4).SequenceEqual(magic)) throw new InvalidDataException("not Arcminute"); var theirs = h[5..Head]; if (h[4] != Msg.Proto) { await s.WriteAsync(magic.Append((byte)Msg.Proto).Concat(new byte[48]).ToArray(), c); throw new InvalidDataException("another version"); } if (!CryptographicOperations.FixedTimeEquals(h.AsSpan(Head), Proof_(secret, "guest", theirs))) throw new InvalidDataException("wrong code"); var mine = RandomNumberGenerator.GetBytes(16); await s.WriteAsync(magic.Append((byte)Msg.Proto).Concat(mine).Concat(Proof_(secret, "host", theirs, mine)).ToArray(), c); return new(s, Keys(secret, theirs, mine), true, theirs.Concat(mine).ToArray());
    }
    static byte[] Keys(byte[] secret, byte[] guest, byte[] host) => HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, 64, guest.Concat(host).ToArray(), "arcminute friends 1"u8.ToArray());
    static byte[] Nonce(ulong n) { var b = new byte[12]; BinaryPrimitives.WriteUInt64LittleEndian(b.AsSpan(4), n); return b; }
    /// <summary>One message as bytes: the length of the text, the text, then an attachment such as a replay.</summary>
    public static byte[] Pack(Msg m, byte[]? blob = null) { var t = JsonSerializer.SerializeToUtf8Bytes(m, Json.Strict); var b = new byte[4 + t.Length + (blob?.Length ?? 0)]; BinaryPrimitives.WriteInt32LittleEndian(b, t.Length); t.CopyTo(b, 4); blob?.CopyTo(b, 4 + t.Length); return b; }
    /// <summary>Only one caller at a time may send, and only one may read.</summary>
    public async Task Send(byte[] plain, CancellationToken c) { if (plain.Length > MaxFrame) throw new InvalidDataException("The message is too large."); var f = new byte[4 + plain.Length + Tag]; BinaryPrimitives.WriteInt32LittleEndian(f, plain.Length); seal.Encrypt(Nonce(sent++), plain, f.AsSpan(4, plain.Length), f.AsSpan(4 + plain.Length), f.AsSpan(0, 4)); await s.WriteAsync(f, c); await s.FlushAsync(c); }
    public async Task<(Msg M, byte[] Blob)> Read(CancellationToken c)
    {
        var h = await Take(s, 4, c, Moved); int n = BinaryPrimitives.ReadInt32LittleEndian(h); if (n < 4 || n > Limit) throw new InvalidDataException("A message has an impossible size."); var f = await Take(s, n + Tag, c, Moved); var p = new byte[n]; try { open.Decrypt(Nonce(got++), f.AsSpan(0, n), f.AsSpan(n), p, h); } catch (CryptographicException) { throw new InvalidDataException("A message was damaged on the way."); }
        int t = BinaryPrimitives.ReadInt32LittleEndian(p); if (t < 2 || t > n - 4) throw new InvalidDataException("A message is damaged."); if (t > MaxText) throw new InvalidDataException("A message has an impossible size."); Text = t; try { return (JsonSerializer.Deserialize<Msg>(p.AsSpan(4, t), Json.Strict) ?? throw new JsonException("empty"), p[(4 + t)..]); } catch (Exception e) when (e is JsonException or NotSupportedException) { throw new InvalidDataException("A message could not be read.", e); }
    }
    public void Dispose() { s.Dispose(); seal.Dispose(); open.Dispose(); }
}
