using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace PhoneBox.Agent;

/// <summary>One mode of a device. <paramref name="Raw"/> is the mode as OpenRGB sent it, which is also how it takes it back;
/// its colours are the last bytes of it.</summary>
internal sealed record OpenRgbMode(string Name, uint ColorMode, uint[] Colors, byte[] Raw)
{
    internal const uint PerLed = 1, OwnColors = 2;
}

/// <summary>One device of OpenRGB: a keyboard, a memory stick, a mainboard... <paramref name="Index"/> is its place in the
/// list, which changes with the list; <paramref name="Identity"/> does not, and never leaves this computer.</summary>
internal sealed record OpenRgbDevice(int Index, string Name, string Identity, int ActiveMode, OpenRgbMode[] Modes, uint[] Colors);

/// <summary>
/// What OpenRGB's SDK server sends, in version 4 of its protocol (OpenRGB 0.9 and newer). Pure, so the tests feed it cut-off
/// answers: every length is checked against what is left before anything is read or allocated.
/// </summary>
internal static class OpenRgbReport
{
    private const int MaxProfiles = 100, MaxProfileName = 100, MaxName = 60;

    private ref struct Cursor(ReadOnlySpan<byte> data)
    {
        private ReadOnlySpan<byte> _rest = data;
        public readonly int Left => _rest.Length;

        public ReadOnlySpan<byte> Take(long count)
        {
            if (count > _rest.Length) throw new InvalidDataException("cut off");
            var taken = _rest[..(int)count];
            _rest = _rest[(int)count..];
            return taken;
        }

        public ushort Short() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
        public uint Int() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
        /// <summary>A length, then the text with its closing NUL.</summary>
        public string Text() => Encoding.UTF8.GetString(Take(Short())).TrimEnd('\0');

        public uint[] Colors()
        {
            var bytes = Take(4L * Short());
            var colors = new uint[bytes.Length / 4];
            for (var i = 0; i < colors.Length; i++) colors[i] = BinaryPrimitives.ReadUInt32LittleEndian(bytes[(4 * i)..]);
            return colors;
        }
    }

    internal static OpenRgbDevice Device(int index, ReadOnlySpan<byte> data)
    {
        var c = new Cursor(data);
        c.Take(4 + 4); // the size again, the type
        var name = c.Text();
        c.Text(); // the vendor
        c.Text(); // the description
        c.Text(); // the firmware's version
        string serial = c.Text(), location = c.Text();
        int modeCount = c.Short(), active = (int)c.Int();
        var modes = new List<OpenRgbMode>(); // grows with what is really there, not with the count
        for (var i = 0; i < modeCount; i++)
        {
            var from = data.Length - c.Left;
            var modeName = c.Text();
            c.Take(11 * 4); // value, flags, the ranges of speed, brightness and colours, speed, brightness, direction
            var colorMode = c.Int();
            var own = c.Colors();
            modes.Add(new(modeName, colorMode, own, data[from..(data.Length - c.Left)].ToArray()));
        }
        for (int i = 0, zones = c.Short(); i < zones; i++)
        {
            c.Text();
            c.Take(4 * 4); // type, least, most and number of LEDs
            c.Take(c.Short()); // the map of a matrix
            for (int s = 0, segments = c.Short(); s < segments; s++) { c.Text(); c.Take(3 * 4); }
        }
        for (int i = 0, leds = c.Short(); i < leds; i++) { c.Text(); c.Take(4); }
        var colors = c.Colors();
        var shown = new string(name.Where(ch => !char.IsControl(ch)).Take(MaxName).ToArray()).Trim();
        return new(index, shown.Length == 0 ? "RGB" : shown, $"{name}\n{serial}\n{location}", active, [.. modes], colors);
    }

    /// <summary>The names of the saved profiles. One that can't be shown as it is is left out, since it is loaded by that name.</summary>
    internal static IReadOnlyList<string> Profiles(ReadOnlySpan<byte> data)
    {
        var c = new Cursor(data);
        c.Take(4);
        var names = new List<string>();
        for (int i = 0, count = c.Short(); i < count; i++)
            if (c.Text() is { Length: > 0 and <= MaxProfileName } name && !name.Any(ch => char.IsControl(ch) || ch == '\uFFFD')) names.Add(name);
        return names.Distinct(StringComparer.Ordinal).Take(MaxProfiles).ToList();
    }
}

/// <summary>One connection to OpenRGB's SDK server on this computer. After any failure it is closed: what was left unread would
/// be taken for the next answer.</summary>
internal sealed class OpenRgbClient : IDisposable
{
    /// <summary>The version it speaks. An older server (before OpenRGB 0.9) is refused, a newer one answers in this version.</summary>
    internal const uint Version = 4;
    /// <summary>The most one packet may announce. A device with a thousand LEDs takes about 30 KB.</summary>
    internal const int MaxPacket = 1024 * 1024;
    internal const int MaxDevices = 64;
    private const int MaxSkipped = 32, HeaderSize = 16;

    private const uint Count = 0, Data = 1, Negotiate = 40, ClientName = 50, ListChanged = 100, ProfileList = 150, ProfileLoad = 152, UpdateLeds = 1050, UpdateMode = 1101;

    private readonly Socket _socket;
    private readonly NetworkStream _stream;
    private bool _listChanged;

    private OpenRgbClient(Socket socket) => (_socket, _stream) = (socket, new(socket, ownsSocket: true));

    /// <summary>Always this computer: OpenRGB has no password, and there is no setting for another address.</summary>
    internal static async Task<OpenRgbClient> Connect(int port, CancellationToken ct)
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try { await socket.ConnectAsync(new IPEndPoint(IPAddress.Loopback, port), ct); }
        catch { socket.Dispose(); throw; }
        var client = new OpenRgbClient(socket);
        try
        {
            var answer = await client.Ask(0, Negotiate, Number(Version), ct);
            if (answer.Length < 4 || BinaryPrimitives.ReadUInt32LittleEndian(answer) < Version) throw new InvalidDataException("too old");
            await client.Send(0, ClientName, "NikoDeck\0"u8.ToArray(), ct);
            return client;
        }
        catch { client.Dispose(); throw; }
    }

    public void Dispose() => _stream.Dispose();

    /// <summary>Every device and the names of the profiles, read again when the list of devices changed until the end of it: a
    /// place in the old list may be another device now.</summary>
    internal async Task<(IReadOnlyList<OpenRgbDevice> Devices, IReadOnlyList<string> Profiles)> Read(CancellationToken ct)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            _listChanged = false;
            var answer = await Ask(0, Count, [], ct);
            if (answer.Length < 4) throw new InvalidDataException("cut off");
            var count = Math.Min(BinaryPrimitives.ReadUInt32LittleEndian(answer), MaxDevices);
            var devices = new List<OpenRgbDevice>();
            for (var i = 0; i < count && !_listChanged; i++) devices.Add(OpenRgbReport.Device(i, await Ask((uint)i, Data, Number(Version), ct)));
            if (_listChanged) continue;
            var profiles = OpenRgbReport.Profiles(await Ask(0, ProfileList, [], ct));
            if (!_listChanged) return (devices, profiles);
        }
        throw new IOException("the list of devices keeps changing");
    }

    internal Task Load(string profile, CancellationToken ct) => Send(0, ProfileLoad, Encoding.UTF8.GetBytes(profile + "\0"), ct);

    /// <summary>Whether OpenRGB said something that was not read yet.</summary>
    internal bool Unread => _stream.DataAvailable;

    /// <summary>Before each write: OpenRGB is told a place in the list, so a change of the list it has announced meanwhile ends
    /// this. It has no way to rule out one in the very moment of the write.</summary>
    private async Task SameList(CancellationToken ct)
    {
        while (Unread) await Next(ct);
        if (_listChanged) throw new IOException("the list of devices changed");
    }

    internal async Task SetMode(int device, int mode, byte[] raw, CancellationToken ct)
    {
        var data = new byte[8 + raw.Length];
        BinaryPrimitives.WriteInt32LittleEndian(data, data.Length);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), mode);
        raw.CopyTo(data, 8);
        await SameList(ct);
        await Send((uint)device, UpdateMode, data, ct);
    }

    internal async Task SetLeds(int device, uint[] colors, CancellationToken ct)
    {
        var data = new byte[6 + 4 * colors.Length];
        BinaryPrimitives.WriteInt32LittleEndian(data, data.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(4), (ushort)colors.Length);
        for (var i = 0; i < colors.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(6 + 4 * i), colors[i]);
        await SameList(ct);
        await Send((uint)device, UpdateLeds, data, ct);
    }

    private static byte[] Number(uint value)
    {
        var bytes = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes, value);
        return bytes;
    }

    private async Task Send(uint device, uint id, byte[] data, CancellationToken ct)
    {
        var packet = new byte[HeaderSize + data.Length];
        "ORGB"u8.CopyTo(packet);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(4), device);
        BinaryPrimitives.WriteUInt32LittleEndian(packet.AsSpan(8), id);
        BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(12), data.Length);
        data.CopyTo(packet, HeaderSize);
        await _stream.WriteAsync(packet, ct);
    }

    /// <summary>Asks and reads the answer to it. OpenRGB also says on its own that its list changed, at any moment.</summary>
    private async Task<byte[]> Ask(uint device, uint id, byte[] data, CancellationToken ct)
    {
        await Send(device, id, data, ct);
        for (var i = 0; i < MaxSkipped; i++)
            if (await Next(ct) is var got && got.Id == id && got.Device == device) return got.Data;
        throw new InvalidDataException("no answer to what was asked");
    }

    private async Task<(uint Device, uint Id, byte[] Data)> Next(CancellationToken ct)
    {
        var header = new byte[HeaderSize];
        await _stream.ReadExactlyAsync(header, ct);
        var size = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(12));
        if (!header.AsSpan(0, 4).SequenceEqual("ORGB"u8) || size > MaxPacket) throw new InvalidDataException("not OpenRGB");
        var data = new byte[size];
        await _stream.ReadExactlyAsync(data, ct);
        var id = BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(8));
        if (id == ListChanged) _listChanged = true;
        return (BinaryPrimitives.ReadUInt32LittleEndian(header.AsSpan(4)), id, data);
    }
}
