using System.Buffers.Binary;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

/// <summary>OpenRGB in the Lights widget, against a small server on this computer that speaks version 4 of its protocol.</summary>
public sealed class OpenRgbTests
{
    private sealed class Mode(string name, uint colorMode, params uint[] colors)
    {
        public string Name = name;
        public uint Speed = 7;
        public readonly uint ColorMode = colorMode;
        public uint[] Colors = colors;
    }

    private sealed class Device(string name, string serial, int active, uint[] leds, params Mode[] modes)
    {
        public readonly string Name = name, Serial = serial;
        public int Active = active;
        public uint[] Leds = leds;
        public Mode[] Modes = modes;

        public byte[] Bytes()
        {
            var w = new Writer();
            w.Int(5).Text(Name).Text("Maker").Text("A device").Text("1.0").Text(Serial).Text("HID: /dev/hidraw3").Short(Modes.Length).Int((uint)Active);
            foreach (var m in Modes) w.Text(m.Name).Int(1).Int(0).Int(0).Int(100).Int(0).Int(100).Int(0).Int(8).Int(m.Speed).Int(80).Int(0).Int(m.ColorMode).Colors(m.Colors);
            w.Short(1).Text("Keys").Int(2).Int(1).Int(9).Int((uint)Leds.Length).Short(12).Int(1).Int(1).Int(0).Short(1).Text("Part").Int(0).Int(0).Int(1);
            w.Short(Leds.Length);
            foreach (var _ in Leds) w.Text("Key").Int(0);
            return w.Colors(Leds).Sized();
        }
    }

    private sealed class Writer
    {
        private readonly List<byte> _bytes = [];
        public Writer Int(uint v) { var b = new byte[4]; BinaryPrimitives.WriteUInt32LittleEndian(b, v); _bytes.AddRange(b); return this; }
        public Writer Short(int v) { _bytes.Add((byte)v); _bytes.Add((byte)(v >> 8)); return this; }
        public Writer Text(string t) { var b = Encoding.UTF8.GetBytes(t + "\0"); Short(b.Length); _bytes.AddRange(b); return this; }
        public Writer Colors(uint[] c) { Short(c.Length); foreach (var v in c) Int(v); return this; }
        public byte[] Bytes => [.. _bytes];
        public byte[] Sized() => [.. new Writer().Int((uint)_bytes.Count + 4).Bytes, .. _bytes];
    }

    /// <summary>Answers as OpenRGB 0.9 does, and takes over what a client sets.</summary>
    private sealed class Server : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        public readonly List<Device> Devices = [];
        public List<string> Profiles = ["Evening", "Work"];
        public readonly List<string> Calls = [];
        public uint Version = 4;
        public int Connections, Open;
        public volatile bool Ignore, IgnoreLeds;
        /// <summary>The request during which the devices trade places, once.</summary>
        public uint? TradeAt;
        public Action<uint>? Asked;
        /// <summary>Replaces the whole answer to a request, header included; the connection ends after it.</summary>
        public Func<uint, byte[]?>? Raw;

        public Server()
        {
            _listener.Start();
            _ = Accept();
        }
        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public void Dispose() => _listener.Stop();

        private async Task Accept()
        {
            try { while (true) _ = Serve(await _listener.AcceptTcpClientAsync()); } catch (Exception e) when (e is SocketException or ObjectDisposedException or InvalidOperationException) { }
        }

        public static byte[] Packet(uint device, uint id, byte[] data, uint? size = null) => [.. "ORGB"u8, .. new Writer().Int(device).Int(id).Int(size ?? (uint)data.Length).Bytes, .. data];

        private async Task Serve(TcpClient client)
        {
            Interlocked.Increment(ref Connections);
            Interlocked.Increment(ref Open);
            try
            {
                using var _ = client;
                var s = client.GetStream();
                var header = new byte[16];
                while (true)
                {
                    await s.ReadExactlyAsync(header);
                    uint device = Read(header, 4), id = Read(header, 8);
                    var data = new byte[Read(header, 12)];
                    await s.ReadExactlyAsync(data);
                    Asked?.Invoke(id);
                    if (Raw?.Invoke(id) is { } raw) { await s.WriteAsync(raw); return; }
                    byte[]? answer = null;
                    lock (Calls)
                        switch (id)
                        {
                            case 40: answer = new Writer().Int(Version).Bytes; break;
                            case 0: answer = new Writer().Int((uint)Devices.Count).Bytes; break;
                            case 1: answer = Devices[(int)device].Bytes(); break;
                            case 150:
                                var w = new Writer().Short(Profiles.Count);
                                foreach (var p in Profiles) w.Text(p);
                                answer = w.Sized();
                                break;
                            case 50: Calls.Add("name " + Encoding.UTF8.GetString(data)); break;
                            case 152: Calls.Add("load " + Encoding.UTF8.GetString(data)); break;
                            case 1101:
                                Assert.Equal((uint)data.Length, Read(data, 0));
                                var index = (int)Read(data, 4);
                                var mode = Devices[(int)device].Modes[index];
                                Calls.Add($"{device} mode {mode.Name}");
                                if (Ignore) break;
                                Devices[(int)device].Active = index;
                                mode.Speed = Read(data, 8 + 2 + mode.Name.Length + 1 + 8 * 4);
                                mode.Colors = Enumerable.Range(0, mode.Colors.Length).Select(i => Read(data, data.Length - 4 * (mode.Colors.Length - i))).ToArray();
                                break;
                            case 1050:
                                Assert.Equal((uint)data.Length, Read(data, 0));
                                Calls.Add($"{device} leds");
                                if (!Ignore && !IgnoreLeds) Devices[(int)device].Leds = Enumerable.Range(0, (data.Length - 6) / 4).Select(i => Read(data, 6 + 4 * i)).ToArray();
                                break;
                        }
                    if (id == TradeAt)
                    {
                        TradeAt = null;
                        lock (Calls) Devices.Reverse();
                        await s.WriteAsync(Packet(0, 100, []));
                    }
                    if (answer is not null) await s.WriteAsync(Packet(device, id, answer));
                }
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or SocketException) { }
            finally { Interlocked.Decrement(ref Open); }
        }

        private static uint Read(byte[] b, int at) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(at));
    }

    private sealed class Fixture : IDisposable
    {
        private static int _writes;
        private readonly string _file = Path.Combine(Directory.CreateTempSubdirectory("phonebox-rgb-").FullName, "config.json");
        public readonly Server Server = new();
        public readonly ConfigStore Config;
        public readonly OpenRgbMonitor Monitor;
        public ValueRateGate Gate = new();

        public Fixture(bool control = true, string light = "", bool page = true, bool enabled = true, TimeSpan? limit = null)
        {
            Server.Devices.Add(new("Keyboard", "K1", 0, [0xFF, 0xFF00], new Mode("Direct", 1), new Mode("Rainbow", 0)));
            Server.Devices.Add(new("Memory", "M1", 1, [0, 0], new Mode("Static", 2, 0x112233), new Mode("Rainbow", 3)));
            Write(control, light, page, enabled);
            Config = new ConfigStore(_file, default(TimeSpan));
            Monitor = new(Config, NullLogger<OpenRgbMonitor>.Instance) { PollEvery = TimeSpan.Zero, Limit = limit ?? TimeSpan.FromSeconds(20) };
        }

        public void Write(bool control = true, string light = "", bool page = true, bool enabled = true)
        {
            File.WriteAllText(_file, JsonSerializer.Serialize(new
            {
                lights = new { enabled = true, openRgb = new { enabled, port = Server.Port } },
                phones = new[] { new { id = "hall", name = "Hall", pages = new[] { "home" } } },
                pages = new object[] { new { id = "home", title = "Home", widgets = Array.Empty<object>() }, new { id = "desk", title = "Desk", enabled = page, widgets = new[] { new { id = "l1", type = "lights", x = 0, y = 0, w = 4, h = 4, options = new { control, light } } } } },
            }));
            File.SetLastWriteTimeUtc(_file, DateTime.UtcNow.AddSeconds(Interlocked.Increment(ref _writes)));
        }

        public async Task<Fixture> Ready()
        {
            await Monitor.PollOnce(default);
            Assert.All(Phone(), l => Assert.Equal("connected", l.State));
            lock (Server.Calls) Server.Calls.Clear();
            return this;
        }

        public IReadOnlyList<LightStatus> Phone(string? device = null) => Monitor.ForPhone(Config.Get(), device);
        public IReadOnlyList<LightProfile> Offers(string? device = null) => Monitor.ProfilesForPhone(Config.Get(), device);
        public LightStatus Row(string name) => Phone().Single(l => l.Name == name);
        public Task<LightsMonitor.Refusal?> Switch(string name, bool on, Func<bool>? still = null) => Monitor.Set(null, "desk/l1", Row(name).Id, on, null, null, Gate, default, still);
        public Task<LightsMonitor.Refusal?> Load(string id) => Monitor.LoadProfile(null, "desk/l1", id, Gate, default);
        public void Dispose() => Server.Dispose();
    }

    [Fact]
    public async Task EveryDeviceIsALightWithItsName()
    {
        using var f = new Fixture();
        await f.Monitor.PollOnce(default);
        Assert.Equal(["Keyboard on=True", "Memory on=True"], f.Phone().Select(l => $"{l.Name} on={l.On}"));
        Assert.Equal(["Evening", "Work"], f.Offers().Select(p => p.Name));
        Assert.Equal(["name NikoDeck\0"], f.Server.Calls);
        var sent = JsonSerializer.Serialize(f.Phone());
        Assert.DoesNotContain("K1", sent);
        Assert.DoesNotContain("hidraw", sent);
        Assert.Empty(f.Phone("hall")); // this phone's pages have no Lights widget
        Assert.Empty(f.Offers("hall"));
    }

    [Fact]
    public async Task TheConnectionIsOpenOnlyWhileAnEnabledPageShowsTheWidget()
    {
        using var f = new Fixture(page: false);
        await f.Monitor.PollOnce(default);
        Assert.Equal(0, f.Server.Connections);
        f.Write();
        await f.Monitor.PollOnce(default);
        await f.Monitor.PollOnce(default);
        Assert.Equal((1, 1), (f.Server.Connections, f.Server.Open)); // one for all readings
        f.Write(page: false);
        await f.Monitor.PollOnce(default);
        for (var i = 0; i < 200 && Volatile.Read(ref f.Server.Open) > 0; i++) await Task.Delay(20);
        Assert.Equal(0, f.Server.Open);
        f.Write(enabled: false);
        await f.Monitor.PollOnce(default);
        Assert.Empty(f.Phone());
        Assert.Equal(1, f.Server.Connections);
    }

    [Fact]
    public async Task OffIsBlackAndOnBringsBackTheColours()
    {
        using var f = await new Fixture().Ready();
        Assert.Null(await f.Switch("Keyboard", false));
        Assert.Equal([0u, 0u], f.Server.Devices[0].Leds);
        Assert.Equal((false, null), (f.Row("Keyboard").On, f.Row("Keyboard").Locked));
        Assert.Null(await f.Switch("Keyboard", true));
        Assert.Equal([0xFFu, 0xFF00u], f.Server.Devices[0].Leds);
        Assert.Equal(["0 mode Direct", "0 leds", "0 mode Direct", "0 leds"], f.Server.Calls);
    }

    [Fact]
    public async Task OnBringsBackTheModeWithItsSettings()
    {
        using var f = await new Fixture().Ready();
        var memory = f.Server.Devices[1];
        memory.Modes[1].Speed = 42;
        Assert.Null(await f.Switch("Memory", false));
        Assert.Equal((0, 0u), (memory.Active, memory.Modes[0].Colors[0])); // Static, black
        memory.Modes[1].Speed = 1;
        Assert.Null(await f.Switch("Memory", true));
        Assert.Equal((1, 42u), (memory.Active, memory.Modes[1].Speed));
        Assert.DoesNotContain("1 leds", f.Server.Calls.Take(1));
    }

    [Fact]
    public async Task ADeviceThatWasDarkAlreadySaysItCannotBeSwitchedOn()
    {
        using var f = new Fixture();
        f.Server.Devices[0].Leds = [0, 0xFF000000]; // the fourth byte is no colour
        await f.Ready();
        Assert.Equal((false, "noOn"), (f.Row("Keyboard").On, f.Row("Keyboard").Locked));
        Assert.Equal(LightsMonitor.NotTaken, await f.Switch("Keyboard", true));
        Assert.Empty(f.Server.Calls);
        // what was kept is not used after someone else set the device
        f.Server.Devices[0].Leds = [5, 5];
        await f.Monitor.PollOnce(default);
        Assert.Null(await f.Switch("Keyboard", false));
        f.Server.Devices[0].Leds = [6, 6];
        await f.Monitor.PollOnce(default);
        f.Server.Devices[0].Leds = [0, 0];
        await f.Monitor.PollOnce(default);
        Assert.Equal("noOn", f.Row("Keyboard").Locked);
    }

    [Fact]
    public async Task ADeviceWithNoWayToBeDarkSaysSoAndItsOwnOffModeIsUsedLast()
    {
        using var f = new Fixture();
        f.Server.Devices.Add(new("Fan", "F1", 0, [], new Mode("Rainbow", 0)));
        f.Server.Devices.Add(new("Mouse", "X1", 0, [], new Mode("Wave", 0), new Mode("Off", 0)));
        await f.Ready();
        Assert.Equal((true, "noOff"), (f.Row("Fan").On, f.Row("Fan").Locked));
        Assert.Equal(LightsMonitor.NotTaken, await f.Switch("Fan", false));
        Assert.Null(await f.Switch("Mouse", false));
        Assert.Null(await f.Switch("Mouse", true));
        Assert.Equal(["3 mode Off", "3 mode Wave"], f.Server.Calls);
    }

    [Fact]
    public async Task AChangeOpenRgbDidNotTakeIsRefused()
    {
        using var f = await new Fixture().Ready();
        f.Server.Ignore = true;
        Assert.Equal(LightsMonitor.NotTaken, await f.Switch("Keyboard", false));
        Assert.True(f.Row("Keyboard").On);
    }

    [Theory]
    [InlineData(1u)] // while the devices are read
    [InlineData(150u)] // after them, with the profiles
    public async Task AChangeGoesToTheSameDeviceWhenTheListChangedMeanwhile(uint during)
    {
        using var f = await new Fixture().Ready();
        f.Server.TradeAt = during; // while it is read before the change, the devices trade places
        Assert.Null(await f.Switch("Keyboard", false));
        Assert.Equal(["1 mode Direct", "1 leds"], f.Server.Calls);
        Assert.Equal("Keyboard", f.Server.Devices[1].Name);
    }

    [Fact]
    public async Task ADeviceWhoseLedsChangedWhileItWasOffSaysItCannotBeSwitchedOn()
    {
        using var f = await new Fixture().Ready();
        Assert.Null(await f.Switch("Keyboard", false));
        f.Server.Devices[0].Leds = [0, 0, 0];
        await f.Monitor.PollOnce(default);
        Assert.Equal((false, "noOn"), (f.Row("Keyboard").On, f.Row("Keyboard").Locked));
        Assert.Equal(LightsMonitor.NotTaken, await f.Switch("Keyboard", true));
    }

    [Fact]
    public async Task AnOffThatWasCutShortDoesNotLoseTheMode()
    {
        using var f = new Fixture();
        f.Server.Devices[0].Active = 1; // Rainbow
        await f.Ready();
        f.Server.IgnoreLeds = true;
        Assert.Equal(LightsMonitor.NotTaken, await f.Switch("Keyboard", false));
        Assert.Equal(0, f.Server.Devices[0].Active); // Direct, with its old colours
        await f.Monitor.PollOnce(default);
        f.Server.IgnoreLeds = false;
        Assert.Null(await f.Switch("Keyboard", false));
        Assert.Null(await f.Switch("Keyboard", true));
        Assert.Equal(1, f.Server.Devices[0].Active);
    }

    [Fact]
    public async Task AColorAfterAnOffThatWasCutShortIsWhatComesBack()
    {
        using var f = new Fixture();
        f.Server.Devices[0].Active = 1; // Rainbow
        Array.Fill(f.Server.Devices[0].Leds, 0x0000FFu); // all red
        await f.Ready();
        f.Server.IgnoreLeds = true;
        Assert.Equal(LightsMonitor.NotTaken, await f.Switch("Keyboard", false));
        f.Server.IgnoreLeds = false;
        Assert.Null(await Paint(f, "Keyboard", "red"));
        Assert.Null(await f.Switch("Keyboard", false));
        Assert.Null(await f.Switch("Keyboard", true));
        Assert.Equal((0, "red"), (f.Server.Devices[0].Active, f.Row("Keyboard").Color));
    }

    [Fact]
    public async Task AColorThatWasNotTakenLeavesTheDeviceInItsOwnMode()
    {
        using var f = new Fixture();
        f.Server.Devices[0].Active = 1; // Rainbow
        await f.Ready();
        f.Server.IgnoreLeds = true;
        Assert.Equal(LightsMonitor.NotTaken, await Paint(f, "Keyboard", "blue"));
        Assert.Equal(1, f.Server.Devices[0].Active);

        f.Server.Calls.Clear();
        f.Server.TradeAt = 1050; // the devices trade places before the answer is read: the way back goes to the same one
        Assert.Equal(LightsMonitor.NotTaken, await Paint(f, "Keyboard", "blue"));
        Assert.Equal(["0 mode Direct", "0 leds", "1 mode Rainbow"], f.Server.Calls);
        Assert.Equal(("Keyboard", 1), (f.Server.Devices[1].Name, f.Server.Devices[1].Active));
    }

    [Fact]
    public async Task AnOffModeThatStillListsAColorShowsNone()
    {
        using var f = new Fixture();
        f.Server.Devices[1].Modes = [new Mode("Off", 2, 0x0000FF), new Mode("Static", 2, 0x0000FF)];
        f.Server.Devices[1].Active = 0;
        await f.Ready();
        Assert.Equal((false, null), (f.Row("Memory").On, f.Row("Memory").Color));
        f.Server.Ignore = true;
        Assert.Equal(LightsMonitor.NotTaken, await Paint(f, "Memory", "red"));
        f.Server.Ignore = false;
        Assert.Null(await Paint(f, "Memory", "red"));
        Assert.Equal((true, "red"), (f.Row("Memory").On, f.Row("Memory").Color));
    }

    [Fact]
    public async Task AModeChosenInOpenRgbMeanwhileIsLeftAlone()
    {
        using var f = new Fixture();
        var keyboard = f.Server.Devices[0];
        keyboard.Active = 1; // Rainbow
        keyboard.Modes = [.. keyboard.Modes, new Mode("Wave", 0)];
        await f.Ready();
        var written = false;
        f.Server.Asked = id => { if (written) keyboard.Active = 2; written |= id == 1050; };
        Assert.Equal(LightsMonitor.NotTaken, await Paint(f, "Keyboard", "blue"));
        Assert.Equal((2, 2), (keyboard.Active, f.Server.Calls.Count));
    }

    [Fact]
    public async Task ADarkDeviceThatTookNoColorCanStillBeSwitchedOn()
    {
        using var f = new Fixture();
        f.Server.Devices[0].Active = 1; // Rainbow
        await f.Ready();
        Assert.Null(await f.Switch("Keyboard", false));
        await CutOffAfterTheColor(f, "Keyboard", "blue", ignore: true);
        Assert.Null(await f.Switch("Keyboard", true));
        Assert.Equal(1, f.Server.Devices[0].Active);
    }

    /// <summary>The connection ends after the color, before it is read again; then it is back.</summary>
    private static async Task CutOffAfterTheColor(Fixture f, string name, string color, bool ignore)
    {
        var written = false;
        f.Server.Raw = id => { if (written) return []; written = id == 1050; return null; };
        f.Server.Ignore = ignore;
        Assert.Equal(LightsMonitor.NotTaken, await Paint(f, name, color));
        (f.Server.Raw, f.Server.Ignore) = (null, false);
        foreach (var on in new[] { false, true }) // off and on in Settings: read again now, not after the wait of a failure
        {
            f.Write(enabled: on);
            await f.Monitor.PollOnce(default);
        }
    }

    [Fact]
    public async Task AColorWhoseReadingFailedIsWhatComesBack()
    {
        using var f = new Fixture();
        f.Server.Devices[0].Active = 1; // Rainbow
        Array.Fill(f.Server.Devices[0].Leds, 0x0000FFu); // all red
        await f.Ready();
        f.Server.IgnoreLeds = true;
        Assert.Equal(LightsMonitor.NotTaken, await f.Switch("Keyboard", false));
        f.Server.IgnoreLeds = false;
        await CutOffAfterTheColor(f, "Keyboard", "red", ignore: false);
        Assert.Null(await f.Switch("Keyboard", false));
        Assert.Null(await f.Switch("Keyboard", true));
        Assert.Equal((0, "red"), (f.Server.Devices[0].Active, f.Row("Keyboard").Color));
    }

    [Fact]
    public async Task WhatWasTakenAwayDuringTheReadingBeforeAChangeIsNotSent()
    {
        using var f = await new Fixture().Ready();
        var (evening, allowed) = (f.Offers()[0].Id, true);
        f.Server.Asked = id => { if (id == 150) allowed = false; }; // the phone is blocked
        Assert.Equal(LightsMonitor.NotAllowed, await f.Switch("Keyboard", false, () => allowed));
        f.Server.Asked = id => { if (id == 150) f.Write(control: false); };
        Assert.Equal(LightsMonitor.NotAllowed, await f.Switch("Keyboard", false));
        f.Server.Asked = null;
        f.Write();
        f.Server.Asked = id => { if (id == 150) f.Write(control: false); };
        Assert.Equal(LightsMonitor.NotAllowed, await f.Load(evening));
        Assert.Empty(f.Server.Calls);
    }

    [Fact]
    public async Task ColoursAreNotSentToAPlaceThatIsAnotherDeviceSinceTheMode()
    {
        using var f = new Fixture();
        using var client = await OpenRgbClient.Connect(f.Server.Port, default);
        var keyboard = (await client.Read(default)).Devices[0];
        f.Server.TradeAt = 1101;
        await client.SetMode(0, 0, keyboard.Modes[0].Raw, default);
        Assert.True(SpinWait.SpinUntil(() => client.Unread, TimeSpan.FromSeconds(20))); // OpenRGB says that its list changed
        await Assert.ThrowsAsync<IOException>(() => client.SetLeds(0, [0, 0], default));
        Assert.DoesNotContain("0 leds", f.Server.Calls);
    }

    [Fact]
    public async Task TwoOfTheSameDeviceAreTwoLights()
    {
        using var f = new Fixture();
        f.Server.Devices.Add(new("Keyboard", "K1", 0, [1], new Mode("Direct", 1)));
        await f.Ready();
        Assert.Equal(3, f.Phone().Select(l => l.Id).Distinct().Count());
    }

    [Fact]
    public async Task OnlyAWidgetThatMayControlTheDeviceChangesIt()
    {
        using var f = await new Fixture().Ready();
        string keyboard = f.Row("Keyboard").Id, evening = f.Offers()[0].Id;
        Assert.Equal(LightsMonitor.NotAllowed, await f.Monitor.Set(null, "desk/other", keyboard, false, null, null, f.Gate, default));
        Assert.Equal(LightsMonitor.NotAllowed, await f.Monitor.Set(null, "desk/l1", "rgb:0", false, null, null, f.Gate, default));
        Assert.Equal(LightsMonitor.BadValue, await f.Monitor.Set(null, "desk/l1", keyboard, null, 50, null, f.Gate, default));
        Assert.Equal(LightsMonitor.NotAllowed, await f.Switch("Keyboard", false, () => false));
        f.Write(light: "memory"); // a widget for one light: not the others, and no profile, which sets them all
        Assert.Equal(["Memory"], f.Phone().Select(l => l.Name));
        Assert.Empty(f.Offers());
        Assert.Equal(LightsMonitor.NotAllowed, await f.Monitor.Set(null, "desk/l1", keyboard, false, null, null, f.Gate, default));
        Assert.Equal(LightsMonitor.NotAllowed, await f.Load(evening));
        f.Write(control: false);
        Assert.Empty(f.Offers());
        Assert.Equal(LightsMonitor.NotAllowed, await f.Switch("Keyboard", false));
        Assert.Equal(LightsMonitor.NotAllowed, await f.Load(evening));
        Assert.Empty(f.Server.Calls);
    }

    private static Task<LightsMonitor.Refusal?> Paint(Fixture f, string name, string color, bool? on = null) =>
        f.Monitor.Set(null, "desk/l1", f.Row(name).Id, on, null, null, f.Gate, default, null, color);

    [Fact]
    public async Task AColourFillsTheWholeDeviceInItsPlainMode()
    {
        using var f = await new Fixture().Ready();
        Assert.Equal((true, null), (f.Row("Keyboard").Colors, f.Row("Keyboard").Color)); // two LEDs of different colours
        Assert.Null(await Paint(f, "Keyboard", "orange"));
        Assert.Equal([0x50FFu, 0x50FFu], f.Server.Devices[0].Leds); // red in the lowest byte
        Assert.Null(await Paint(f, "Memory", "blue")); // from Rainbow to Static, which has the colour in the mode itself
        Assert.Equal((0, 0xFF0000u), (f.Server.Devices[1].Active, f.Server.Devices[1].Modes[0].Colors[0]));
        Assert.Equal(["orange", "blue"], f.Phone().Select(l => l.Color));
        Assert.Equal(["0 mode Direct", "0 leds", "1 mode Static"], f.Server.Calls);
    }

    [Fact]
    public async Task AColourSwitchesOnADeviceThatWasDarkAlready()
    {
        using var f = new Fixture();
        f.Server.Devices[0].Leds = [0, 0];
        await f.Ready();
        Assert.Equal("noOn", f.Row("Keyboard").Locked);
        Assert.Null(await Paint(f, "Keyboard", "red"));
        Assert.Equal((true, null, "red"), (f.Row("Keyboard").On, f.Row("Keyboard").Locked, f.Row("Keyboard").Color));
    }

    [Fact]
    public async Task OnlyThePresetsAreTakenAndOnlyByADeviceWithAPlainMode()
    {
        using var f = new Fixture();
        f.Server.Devices.Add(new("Fan", "F1", 0, [], new Mode("Rainbow", 0), new Mode("Off", 0)));
        await f.Ready();
        Assert.False(f.Row("Fan").Colors);
        Assert.Equal(LightsMonitor.NotTaken, await Paint(f, "Fan", "red"));
        foreach (var other in new[] { "#ff0000", "Red", "" }) Assert.Equal(LightsMonitor.BadValue, await Paint(f, "Keyboard", other));
        Assert.Equal(LightsMonitor.BadValue, await Paint(f, "Keyboard", "red", on: true)); // one thing at a time
        f.Write(control: false);
        Assert.Equal(LightsMonitor.NotAllowed, await Paint(f, "Keyboard", "red"));
        Assert.Empty(f.Server.Calls);
    }

    [Fact]
    public async Task AProfileIsLoadedByTheNameOpenRgbListed()
    {
        using var f = await new Fixture().Ready();
        Assert.Equal(LightsMonitor.NotAllowed, await f.Load("Work")); // a name is not an id
        Assert.Null(await f.Load(f.Offers()[1].Id));
        // then the modes are set, which OpenRGB leaves to the one who loaded it
        Assert.Equal(["load Work\0", "0 mode Direct", "0 leds", "1 mode Rainbow"], f.Server.Calls);
        var gone = f.Offers()[0].Id;
        f.Server.Profiles = ["Work"];
        Assert.Equal(LightsMonitor.NotTaken, await f.Load(gone)); // deleted a moment ago
    }

    [Fact]
    public async Task AProfileWhoseNameCannotBeShownIsLeftOut()
    {
        using var f = new Fixture();
        f.Server.Profiles = ["Good", "Bad\nname", "", new string('x', 101), "Good"];
        await f.Ready();
        Assert.Equal(["Good"], f.Offers().Select(p => p.Name));
    }

    [Theory]
    [InlineData(40u)]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(150u)]
    public async Task AnOversizedAnswerIsRefusedBeforeItIsRead(uint which)
    {
        using var f = new Fixture();
        f.Server.Raw = id => id == which ? Server.Packet(0, id, [], int.MaxValue) : null;
        await f.Monitor.PollOnce(default);
        Assert.Equal(("OpenRGB", "error", "openRgbOther"), (f.Phone().Single().Name, f.Phone().Single().State, f.Phone().Single().ErrorKind));
        f.Server.Raw = id => id == which ? Server.Packet(0, id, [], uint.MaxValue) : null;
        using var again = new Fixture();
        again.Server.Raw = f.Server.Raw;
        await again.Monitor.PollOnce(default);
        Assert.Equal("openRgbOther", again.Phone().Single().ErrorKind);
    }

    [Theory]
    [InlineData(40u)]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(150u)]
    public async Task AnAnswerThatEndsEarlyIsAnError(uint which)
    {
        using var f = new Fixture();
        f.Server.Raw = id => id == which ? Server.Packet(0, id, [1, 0], 400) : null;
        await f.Monitor.PollOnce(default);
        Assert.Equal("openRgb", f.Phone().Single().ErrorKind);
        // the packet is whole, what is in it is not
        using var again = new Fixture();
        again.Server.Raw = id => id == which ? Server.Packet(0, id, [1, 0]) : null;
        await again.Monitor.PollOnce(default);
        Assert.Equal("openRgbOther", again.Phone().Single().ErrorKind);
    }

    [Fact]
    public void ADeviceCutOffAnywhereIsRefused()
    {
        var whole = new Device("Keyboard", "K1", 0, [1, 2], new Mode("Direct", 1), new Mode("Static", 2, 3)).Bytes();
        var device = OpenRgbReport.Device(0, whole);
        Assert.Equal(("Keyboard", 2, 2), (device.Name, device.Modes.Length, device.Colors.Length));
        for (var length = 0; length < whole.Length; length++) Assert.Throws<InvalidDataException>(() => OpenRgbReport.Device(0, whole.AsSpan(0, length)));
        var many = new Writer().Int(0).Int(0).Text("").Text("").Text("").Text("").Text("").Text("").Short(ushort.MaxValue).Int(0).Bytes; // 65,535 modes, none there
        Assert.Throws<InvalidDataException>(() => OpenRgbReport.Device(0, many));
    }

    [Fact]
    public async Task SomethingElseAnOlderOpenRgbAndNoAnswerAreToldApart()
    {
        using var other = new Fixture();
        other.Server.Raw = _ => Encoding.ASCII.GetBytes("HTTP/1.1 400 Bad Request\r\n\r\n");
        await other.Monitor.PollOnce(default);
        Assert.Equal("openRgbOther", other.Phone().Single().ErrorKind);
        using var old = new Fixture();
        old.Server.Version = 3;
        await old.Monitor.PollOnce(default);
        Assert.Equal("openRgbOther", old.Phone().Single().ErrorKind);
        using var newer = new Fixture();
        newer.Server.Version = 6; // answers in the version it was asked in
        await newer.Ready();
        using var closed = new Fixture();
        closed.Server.Dispose();
        await closed.Monitor.PollOnce(default);
        Assert.Equal("openRgb", closed.Phone().Single().ErrorKind);
        using var silent = new Fixture(limit: TimeSpan.FromMilliseconds(300));
        silent.Server.Raw = _ => { Thread.Sleep(2000); return []; };
        await silent.Monitor.PollOnce(default);
        Assert.Equal("openRgb", silent.Phone().Single().ErrorKind);
    }

    [Fact]
    public async Task OneDeviceTakesOnlySoManyChangesASecond()
    {
        using var f = await new Fixture().Ready();
        var id = f.Row("Keyboard").Id;
        for (var i = 0; i < 100 && f.Gate.TryTake("light:rgb:" + id); i++) { }
        Assert.Equal(LightsMonitor.TooFast, await f.Switch("Keyboard", false));
        Assert.Empty(f.Server.Calls);
    }

    [Fact]
    public void ItIsOffByDefaultAndOnlyThePortCanBeSet()
    {
        var c = LightsConfig.Normalized(null);
        Assert.Equal((false, 6742), (c.OpenRgb.Enabled, c.OpenRgb.Port));
        Assert.Equal(6742, LightsConfig.Normalized(new() { OpenRgb = new() { Port = 70000 } }).OpenRgb.Port);
        Assert.Equal(6742, LightsConfig.Normalized(new() { OpenRgb = null! }).OpenRgb.Port);
        Assert.Equal(["Enabled", "Port"], typeof(OpenRgbConfig).GetProperties().Select(p => p.Name).Order());
        Assert.True(Lan.AllowedOverLan("/api/lights/profile/rgb:1"));
    }
}
