using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace PhoneBox.Agent;

/// <summary>A profile saved in OpenRGB, as the phone gets it. It is loaded by this id, never by a name from the phone.</summary>
public sealed record LightProfile(string Id, string Name);

/// <summary>
/// The devices and saved profiles of OpenRGB on this computer, for the Lights widget. The connection is open only while a
/// Lights widget is on an enabled page. OpenRGB has no switch: "off" makes a device dark, and what it showed before is kept in
/// memory to bring it back. A device that was dark already can't be switched on, and its row says so.
/// </summary>
public sealed class OpenRgbMonitor : BackgroundService
{
    /// <summary>Begins the id of every device. An Elgato light's id never has a colon.</summary>
    internal const string IdPrefix = "rgb:";
    internal const string Unreachable = "openRgb", NotOpenRgb = "openRgbOther";
    /// <summary>Why a device can't be switched: it was dark before NikoDeck could keep its colours, or it has no way to be dark.</summary>
    internal const string NoOn = "noOn", NoOff = "noOff";

    private sealed record Reading(string State, string? ErrorKind, IReadOnlyList<(string Id, OpenRgbDevice Device)> Devices, IReadOnlyList<LightProfile> Profiles,
        IReadOnlyDictionary<string, Before> Kept); // a copy of _before at this reading
    private static readonly IReadOnlyDictionary<string, Before> Nothing = new Dictionary<string, Before>();
    private static readonly Reading Waiting = new(LightsMonitor.Connecting, null, [], [], Nothing);
    /// <summary>What a device showed before it was switched off. <paramref name="Halfway"/> is the mode it is made dark in, until
    /// it was seen dark: a failure can come between the mode and the colours.</summary>
    private sealed record Before(int Mode, string ModeName, byte[] Raw, uint[] Colors, int? Halfway);

    private readonly ConfigStore _config;
    private readonly ILogger<OpenRgbMonitor> _log;
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    /// <summary>One at a time: a reading from before a change never lands after it. Also guards the fields below.</summary>
    private readonly SemaphoreSlim _turn = new(1, 1);
    private readonly Dictionary<string, Before> _before = new(StringComparer.Ordinal);
    private OpenRgbClient? _client;
    private int _port;
    private DateTime _due;
    private TimeSpan _wait;
    private volatile Reading _last = Waiting;

    internal TimeSpan PollEvery { get; init; } = TimeSpan.FromSeconds(3);
    /// <summary>For one reading or one change with its reading; with <see cref="TurnLimit"/> less than the 10 seconds after
    /// which the panel gives up.</summary>
    internal TimeSpan Limit { get; init; } = TimeSpan.FromSeconds(5);
    internal TimeSpan TurnLimit { get; init; } = TimeSpan.FromSeconds(3);

    public OpenRgbMonitor(ConfigStore config, ILogger<OpenRgbMonitor> log)
    {
        _config = config;
        _log = log;
    }

    private static bool Enabled(AgentConfig c) => c.Lights.Enabled && c.Lights.OpenRgb.Enabled;
    private static bool Shown(AgentConfig c) => Enabled(c) && PanelWidgets.OnEnabledPages(c, LightsMonitor.WidgetType).Any();
    private static string LightName(WidgetConfig w) => (w.Str("light") ?? "").Trim();
    private static bool ShowsLight(WidgetConfig w, OpenRgbDevice d) => LightName(w) is not { Length: > 0 } name || string.Equals(d.Name, name, StringComparison.OrdinalIgnoreCase);
    /// <summary>A profile sets every device, so a widget for one light does not offer them.</summary>
    private static bool ShowsProfiles(WidgetConfig w) => w.Bool("control") == true && LightName(w).Length == 0;

    // ---------------------------------------------------------------- what the phone gets

    /// <summary>The devices the phone's own Lights widgets show; one row for all while OpenRGB has not answered or fails.</summary>
    internal IReadOnlyList<LightStatus> ForPhone(AgentConfig c, string? deviceId)
    {
        if (!Enabled(c)) return [];
        var widgets = PanelWidgets.OnPagesOf(c, deviceId, LightsMonitor.WidgetType).ToList();
        if (widgets.Count == 0) return [];
        var last = _last; // once: the devices and what was kept for them are of the same reading
        if (last.State != LightsMonitor.Connected) return [new(IdPrefix, "OpenRGB", last.State, last.ErrorKind, null, null, null, "")];
        return last.Devices.Where(d => widgets.Any(w => ShowsLight(w, d.Device))).Select(d =>
        {
            var on = IsOn(d.Device);
            // the id is of this run and this port already, so there is no other target to tell apart
            return new LightStatus(d.Id, d.Device.Name, last.State, null, on, null, null, "") { Locked = on ? Dark(d.Device) is null ? NoOff : null : Fits(d.Device, last.Kept.GetValueOrDefault(d.Id)) ? null : NoOn, Colors = Plain(d.Device, 0) is not null, Color = ColorOf(d.Device) };
        }).ToList();
    }

    internal IReadOnlyList<LightProfile> ProfilesForPhone(AgentConfig c, string? deviceId) =>
        Enabled(c) && PanelWidgets.OnPagesOf(c, deviceId, LightsMonitor.WidgetType).Any(ShowsProfiles) ? _last.Profiles : [];

    /// <summary>An id of this run of this agent: made from the serial number and the place in the computer, but not telling them.</summary>
    private string IdOf(string kind, string what) => IdPrefix + Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes($"{kind}\n{_port}\n{what}")), 0, 8).ToLowerInvariant();

    // ---------------------------------------------------------------- on and off

    private const uint Rgb = 0xFFFFFF; // the fourth byte of a colour is not used

    internal static bool IsOn(OpenRgbDevice d)
    {
        if (d.ActiveMode < 0 || d.ActiveMode >= d.Modes.Length) return true;
        if (IsOffMode(d.Modes[d.ActiveMode])) return false;
        var colors = Shows(d);
        return colors.Length == 0 || colors.Any(c => (c & Rgb) != 0);
    }

    /// <summary>The colours the active mode shows, none for one that makes its own.</summary>
    private static uint[] Shows(OpenRgbDevice d) => d.Modes.ElementAtOrDefault(d.ActiveMode) switch
    {
        { ColorMode: OpenRgbMode.PerLed } => d.Colors,
        { ColorMode: OpenRgbMode.OwnColors } mode => mode.Colors,
        _ => [],
    };

    /// <summary>The preset that all of the device shows, null for anything else. An Off mode may still list colours it doesn't show.</summary>
    internal static string? ColorOf(OpenRgbDevice d) =>
        IsOn(d) && Shows(d) is { Length: > 0 } colors && colors.All(c => (c & Rgb) == (colors[0] & Rgb)) ? LightColors.All.FirstOrDefault(c => c.Rgb == (colors[0] & Rgb))?.Id : null;

    private static bool IsOffMode(OpenRgbMode m) => string.Equals(m.Name, "Off", StringComparison.OrdinalIgnoreCase);

    /// <summary>How to make a device dark: all black, else its own Off mode. Null when it has neither.</summary>
    internal static (int Mode, byte[] Raw, uint[]? Leds)? Dark(OpenRgbDevice d) =>
        Plain(d, 0) ?? (Array.FindIndex(d.Modes, IsOffMode) is >= 0 and var off ? (off, d.Modes[off].Raw, null) : null);

    /// <summary>How to give all of a device one colour, in the mode OpenRGB itself takes for that: Direct, Custom or Static, in
    /// that order. Null when it has none of them.</summary>
    internal static (int Mode, byte[] Raw, uint[]? Leds)? Plain(OpenRgbDevice d, uint color)
    {
        foreach (var name in new[] { "Direct", "Custom", "Static" })
            for (var i = 0; i < d.Modes.Length; i++)
            {
                var m = d.Modes[i];
                if (m.Name != name) continue;
                if (m.ColorMode == OpenRgbMode.PerLed && d.Colors.Length > 0) return (i, m.Raw, Enumerable.Repeat(color, d.Colors.Length).ToArray());
                if (m.ColorMode != OpenRgbMode.OwnColors || m.Colors.Length == 0) continue;
                var raw = (byte[])m.Raw.Clone();
                for (var at = raw.Length - 4 * m.Colors.Length; at < raw.Length; at += 4) BinaryPrimitives.WriteUInt32LittleEndian(raw.AsSpan(at), color);
                return (i, raw, null);
            }
        return null;
    }

    /// <summary>Whether what was kept can be set again: the same mode and as many LEDs as before.</summary>
    private static bool Fits(OpenRgbDevice d, Before? b) => b is not null && d.Modes.ElementAtOrDefault(b.Mode)?.Name == b.ModeName && d.Colors.Length == b.Colors.Length;

    private static async Task Apply(OpenRgbClient client, OpenRgbDevice d, int mode, byte[] raw, uint[]? leds, CancellationToken ct)
    {
        await client.SetMode(d.Index, mode, raw, ct);
        if (leds is { Length: > 0 }) await client.SetLeds(d.Index, leds, ct);
    }

    // ---------------------------------------------------------------- reading

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        try
        {
            while (!ct.IsCancellationRequested)
            {
                await PollOnce(ct);
                await Task.Delay(TimeSpan.FromSeconds(1), ct);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { }
        finally
        {
            await _turn.WaitAsync(CancellationToken.None); // a change under way ends within its limit
            try { Close(); } finally { _turn.Release(); }
        }
    }

    internal async Task PollOnce(CancellationToken ct)
    {
        if (!_turn.Wait(0, CancellationToken.None)) return; // busy: a change, which reads the devices too
        try
        {
            var c = _config.Get();
            if (!Shown(c) || c.Lights.OpenRgb.Port != _port)
            {
                Close();
                (_last, _due, _wait, _port) = (Waiting, default, default, c.Lights.OpenRgb.Port);
                if (!Shown(c)) return;
            }
            if (DateTime.UtcNow < _due) return;
            using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
            limit.CancelAfter(Limit);
            try { await Read(limit.Token); }
            catch (Exception e) when (!ct.IsCancellationRequested) { Failed(e); }
        }
        finally { _turn.Release(); }
    }

    private void Close()
    {
        _client?.Dispose();
        _client = null;
    }

    private void Failed(Exception e)
    {
        Close();
        var kind = e is InvalidDataException ? NotOpenRgb : Unreachable;
        if (_last.ErrorKind != kind) _log.LogInformation("openrgb: {Kind}", kind);
        _last = new(LightsMonitor.Error, kind, [], [], Nothing);
        _wait = TimeSpan.FromSeconds(Math.Clamp(_wait.TotalSeconds * 2, 5, 60));
        _due = DateTime.UtcNow + _wait;
    }

    /// <summary>Reads the devices and the profiles, over the open connection or a new one.</summary>
    private async Task Read(CancellationToken ct)
    {
        _client ??= await OpenRgbClient.Connect(_port, ct);
        var (devices, profiles) = await _client.Read(ct);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var listed = new List<(string, OpenRgbDevice)>();
        foreach (var d in devices)
        {
            var twin = seen[d.Identity] = seen.GetValueOrDefault(d.Identity) + 1; // two that can't be told apart: by their order
            var id = IdOf("device", $"{twin}\n{d.Identity}");
            listed.Add((id, d));
            if (_before.GetValueOrDefault(id) is not { } b) continue;
            if (!IsOn(d)) _before[id] = b with { Halfway = null };
            // on again, by whoever: the next "off" keeps what it shows then. Not when that is still its old colours in the new
            // mode, where an "off" was cut short
            else if (b.Halfway != d.ActiveMode || !d.Colors.SequenceEqual(b.Colors)) _before.Remove(id);
        }
        _last = new(LightsMonitor.Connected, null, listed, profiles.Select(p => new LightProfile(IdOf("profile", p), p)).ToList(),
            new Dictionary<string, Before>(_before, StringComparer.Ordinal));
        _wait = TimeSpan.Zero;
        _due = DateTime.UtcNow + PollEvery;
    }

    // ---------------------------------------------------------------- changes

    private static WidgetConfig? Controlling(AgentConfig c, string? deviceId, string? widget) =>
        Enabled(c) && PanelWidgets.Find(c, deviceId, widget, LightsMonitor.WidgetType) is { } w && w.Bool("control") == true ? w : null;

    private OpenRgbDevice? Controlled(AgentConfig c, string? deviceId, string? widget, string id) =>
        Controlling(c, deviceId, widget) is { } w ? _last.Devices.Where(d => d.Id == id && ShowsLight(w, d.Device)).Select(d => d.Device).FirstOrDefault() : null;

    private LightProfile? Offered(AgentConfig c, string? deviceId, string? widget, string id) =>
        Controlling(c, deviceId, widget) is { } w && ShowsProfiles(w) ? _last.Profiles.FirstOrDefault(p => p.Id == id) : null;

    /// <summary>Switches one device on or off or gives it one of the colours, after the same checks as for the other lights (<see cref="LightsMonitor.Set"/>).</summary>
    /// <returns>Null when it is now as asked, or why not.</returns>
    public Task<LightsMonitor.Refusal?> Set(string? deviceId, string? widget, string id, bool? on, int? brightness, int? temperature, ValueRateGate gate, CancellationToken ct, Func<bool>? stillAllowed = null, string? color = null)
    {
        if (Controlled(_config.Get(), deviceId, widget, id) is null) return Task.FromResult<LightsMonitor.Refusal?>(LightsMonitor.NotAllowed);
        if (LightChange.From(on, brightness, temperature, color: color) is not { Brightness: null, Temperature: null } asked) return Task.FromResult<LightsMonitor.Refusal?>(LightsMonitor.BadValue);
        return Change(id, c => Controlled(c, deviceId, widget, id) is not null, gate, stillAllowed, async (client, limit) =>
        {
            var device = _last.Devices.FirstOrDefault(d => d.Id == id).Device;
            if (device is null) return false;
            if (asked.Color is { } preset)
            {
                if (Plain(device, preset.Rgb) is not { } plain) return false;
                await Apply(client, device, plain.Mode, plain.Raw, plain.Leds, limit);
                // what an "off" that was cut short kept is over now, also when the reading fails; what a finished one kept goes
                // when a reading shows the device on
                var kept = _before.GetValueOrDefault(id);
                if (kept?.Halfway is not null) _before.Remove(id);
                await Read(limit);
                var now = _last.Devices.FirstOrDefault(d => d.Id == id).Device;
                if (now is null || ColorOf(now) == preset.Id) return now is not null;
                // the mode was taken and the color was not: back to what the device showed, at its place in the list of now
                if (plain.Mode != device.ActiveMode && now.ActiveMode == plain.Mode && device.Modes.ElementAtOrDefault(device.ActiveMode) is { } was
                    && Fits(now, new(device.ActiveMode, was.Name, was.Raw, device.Colors, null)))
                    await Apply(client, now, device.ActiveMode, was.Raw, was.ColorMode == OpenRgbMode.PerLed ? device.Colors : null, limit);
                if (kept is not null) _before[id] = kept;
                await Read(limit);
                return false;
            }
            var want = asked.On == true;
            if (IsOn(device) == want) return true;
            if (want)
            {
                if (_before.GetValueOrDefault(id) is not { } b || !Fits(device, b)) return false;
                await Apply(client, device, b.Mode, b.Raw, b.Colors, limit);
            }
            else
            {
                if (Dark(device) is not { } dark) return false;
                // still there only when an earlier "off" was cut short: then that is what the device showed
                if (device.Modes.ElementAtOrDefault(device.ActiveMode) is { } mode) _before.TryAdd(id, new(device.ActiveMode, mode.Name, mode.Raw, device.Colors, dark.Mode));
                await Apply(client, device, dark.Mode, dark.Raw, dark.Leds, limit);
            }
            await Read(limit);
            return _last.Devices.Any(d => d.Id == id && IsOn(d.Device) == want);
        }, ct);
    }

    /// <summary>Loads one of the profiles the agent read. The name that goes to OpenRGB is the one from its own list.</summary>
    public Task<LightsMonitor.Refusal?> LoadProfile(string? deviceId, string? widget, string id, ValueRateGate gate, CancellationToken ct, Func<bool>? stillAllowed = null)
    {
        if (Offered(_config.Get(), deviceId, widget, id) is null) return Task.FromResult<LightsMonitor.Refusal?>(LightsMonitor.NotAllowed);
        return Change("profile", c => Controlling(c, deviceId, widget) is { } w && ShowsProfiles(w), gate, stillAllowed, async (client, limit) =>
        {
            if (_last.Profiles.FirstOrDefault(p => p.Id == id) is not { } profile) return false;
            await client.Load(profile.Name, limit);
            // the server takes the modes over but does not set them on the devices: its protocol leaves that to the client
            await Read(limit);
            foreach (var (_, d) in _last.Devices)
                if (d.Modes.ElementAtOrDefault(d.ActiveMode) is { } mode) await Apply(client, d, d.ActiveMode, mode.Raw, mode.ColorMode == OpenRgbMode.PerLed ? d.Colors : null, limit);
            await Read(limit); // answered only after OpenRGB has taken all of them
            return true;
        }, ct);
    }

    /// <summary>The wait for the turn, the checks once more, a new reading (the list may have changed), then the change.</summary>
    private async Task<LightsMonitor.Refusal?> Change(string what, Func<AgentConfig, bool> allowed, ValueRateGate gate, Func<bool>? stillAllowed, Func<OpenRgbClient, CancellationToken, Task<bool>> change, CancellationToken ct)
    {
        if (!gate.TryTake("light:" + IdPrefix + what)) return LightsMonitor.TooFast;
        if (!await _turn.WaitAsync(TurnLimit, ct)) return LightsMonitor.NotTaken;
        try
        {
            bool Allowed()
            {
                var now = _config.GetLive().Config; // first: stillAllowed reads the same settings, from the store's short memory
                return stillAllowed?.Invoke() != false && allowed(now) && now.Lights.OpenRgb.Port == _port;
            }
            if (!Allowed()) return LightsMonitor.NotAllowed;
            // not ended by a phone that hangs up: a device would stay half changed
            using var limit = new CancellationTokenSource(Limit);
            try
            {
                await Read(limit.Token);
                if (!Allowed()) return LightsMonitor.NotAllowed; // that can take seconds
                return await change(_client!, limit.Token) ? null : LightsMonitor.NotTaken;
            }
            catch (Exception e)
            {
                Failed(e);
                return LightsMonitor.NotTaken;
            }
        }
        finally { _turn.Release(); }
    }
}
