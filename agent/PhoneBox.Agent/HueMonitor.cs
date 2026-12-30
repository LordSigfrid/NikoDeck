using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>One light as a Hue bridge lists it. The temperatures are in kelvin, null for a light that has none (or shows a colour).</summary>
internal sealed record HueLight(string Id, string Name, bool On, int? Brightness, int? Temperature, int? MinTemperature, int? MaxTemperature)
{
    /// <summary>Whether it is a colour lamp, and the preset it shows (<see cref="LightColors"/>); null while it is white or another colour.</summary>
    public bool Colors { get; init; }
    public string? Color { get; init; }
}

/// <summary>What a Hue bridge sends and takes (its API v2). Pure, so the tests feed it saved answers.</summary>
internal static class HueReport
{
    internal const int MaxLights = 200, LinkButton = 101;
    // the mired range of the API itself, for a light that does not say its own
    private const int MinMired = 153, MaxMired = 500, Step = 50;

    /// <summary>The lights of <c>/clip/v2/resource/light</c>, by name.</summary>
    internal static List<HueLight> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (Get(doc.RootElement, "data") is not { ValueKind: JsonValueKind.Array } data) throw new JsonException("not a bridge");
        return data.EnumerateArray().Select(Light).OfType<HueLight>().Take(MaxLights)
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.Id, StringComparer.Ordinal).ToList();
    }

    private static HueLight? Light(JsonElement l)
    {
        if (!Guid.TryParseExact(Text(Get(l, "id")), "D", out var id) || Get(Get(l, "on"), "on") is not { ValueKind: JsonValueKind.True or JsonValueKind.False } on) return null;
        var name = new string((Text(Get(Get(l, "metadata"), "name")) ?? "").Where(ch => !char.IsControl(ch)).Take(LightsConfig.MaxName).ToArray()).Trim();
        int? now = null, min = null, max = null;
        if (Get(l, "color_temperature") is { ValueKind: JsonValueKind.Object } ct)
        {
            // some lights say 0 or 65535 for a limit they do not know
            var schema = Get(ct, "mirek_schema");
            var cool = Number(Get(schema, "mirek_minimum")) is >= MinMired and <= MaxMired and { } a ? (int)a : MinMired;
            var warm = Number(Get(schema, "mirek_maximum")) is >= MinMired and <= MaxMired and { } b && b > cool ? (int)b : MaxMired;
            (min, max) = ((int)Math.Ceiling(1_000_000.0 / warm / Step) * Step, (int)Math.Floor(1_000_000.0 / cool / Step) * Step);
            if (min > max) (min, max) = (null, null); // too narrow for a step: nothing to choose
            else if (Number(Get(ct, "mirek")) is > 0 and { } mired) now = Math.Clamp((int)Math.Round(1_000_000.0 / mired / Step) * Step, min.Value, max.Value);
        }
        var xy = Get(Get(l, "color"), "xy");
        return new(id.ToString("D"), name.Length == 0 ? "Light" : name, on.ValueKind == JsonValueKind.True,
            Number(Get(Get(l, "dimming"), "brightness")) is { } level ? (int)Math.Clamp(Math.Round(level), 1, 100) : null, now, min, max)
        {
            Colors = xy is not null,
            Color = now is null && Number(Get(xy, "x")) is { } x && Number(Get(xy, "y")) is { } y ? LightColors.Near(x, y)?.Id : null,
        };
    }

    /// <summary>What a colour lamp with a white of its own gets for the white preset, in kelvin: a better white than its colours mix.</summary>
    private const int PresetWhite = 4000;

    /// <summary>A colour also switches the lamp on, since the bridge refuses one for a lamp that is off.</summary>
    internal static LightChange For(HueLight light, LightChange c) => c.Color is null ? c
        : c.Color.Id == LightColors.White && light is { MinTemperature: { } min, MaxTemperature: { } max } ? new(true, null, Math.Clamp(PresetWhite, min, max))
        : c with { On = true };

    internal static string Body(LightChange c)
    {
        var parts = new List<string>();
        if (c.On is { } on) parts.Add(on ? "\"on\":{\"on\":true}" : "\"on\":{\"on\":false}");
        if (c.Brightness is { } level) parts.Add($"\"dimming\":{{\"brightness\":{level}}}");
        if (c.Temperature is { } kelvin) parts.Add($"\"color_temperature\":{{\"mirek\":{Math.Clamp((int)Math.Round(1_000_000.0 / kelvin), MinMired, MaxMired)}}}");
        if (c.Color?.Xy is var (x, y)) parts.Add(string.Create(CultureInfo.InvariantCulture, $"\"color\":{{\"xy\":{{\"x\":{x},\"y\":{y}}}}}"));
        return "{" + string.Join(',', parts) + "}";
    }

    /// <summary>Whether the bridge took a change: it can answer 207 with an error, for example for a lamp that is off.</summary>
    internal static bool Taken(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return Get(doc.RootElement, "errors") is not { ValueKind: JsonValueKind.Array } errors || errors.GetArrayLength() == 0;
    }

    /// <summary>The bridge's answer to a request for a key: the key, or the number of its error (<see cref="LinkButton"/>: not pressed).</summary>
    internal static (string? Key, int Error) Granted(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement is not { ValueKind: JsonValueKind.Array } all || all.GetArrayLength() == 0) throw new JsonException("not a bridge");
        // the key goes into a request header: nothing but plain characters
        if (Text(Get(Get(all[0], "success"), "username")) is { Length: > 0 and <= 128 } key && key.All(ch => ch is > ' ' and <= '~')) return (key, 0);
        return Number(Get(Get(all[0], "error"), "type")) is { } type ? (null, (int)type) : throw new JsonException("not a bridge");
    }

    private static JsonElement? Get(JsonElement? o, string name) => o is { ValueKind: JsonValueKind.Object } e && e.TryGetProperty(name, out var v) ? v : null;
    private static string? Text(JsonElement? v) => v is { ValueKind: JsonValueKind.String } e ? e.GetString() : null;
    private static double? Number(JsonElement? v) => v is { ValueKind: JsonValueKind.Number } e && e.TryGetDouble(out var d) ? d : null;
}

/// <summary>What Settings › Lights shows of the bridge: whether it is connected and at which address, never the key.</summary>
public sealed record HuePairing(bool Paired, string? Host, string? ErrorKind);

/// <summary>
/// The lights of one Philips Hue bridge on the local network, for the Lights widget, read only while a Lights widget is on an
/// enabled page. The bridge gives its key after a press of its own button. The certificate it shows then is kept with the
/// key, and the key goes to that certificate only: with any other one the bridge has to be connected again.
/// </summary>
public sealed class HueMonitor : BackgroundService
{
    /// <summary>Begins the id of every Hue light. An Elgato light's id never has a colon.</summary>
    internal const string IdPrefix = "hue:";
    internal const string Unreachable = "hue", Again = "hueAgain", NotBridge = "hueOther", NotLocal = "notLocal", Button = "button";
    private const int MaxAnswer = 1024 * 1024;

    /// <summary>What the file at <see cref="GrantPath"/> holds.</summary>
    internal sealed record Grant(string Host, string Fingerprint, string Key);
    private sealed record Reading(string State, string? ErrorKind, IReadOnlyList<HueLight> Lights);
    private static readonly Reading Waiting = new(LightsMonitor.Connecting, null, []);

    /// <summary>One connected bridge. Connecting or forgetting makes a new one, so nothing of another bridge is left in it.</summary>
    private sealed class Link(Grant grant, HttpClient http, TrueNasRpc.Trust trust)
    {
        public readonly Grant Grant = grant;
        public readonly HttpClient Http = http;
        public readonly TrueNasRpc.Trust Trust = trust;
        /// <summary>One request at a time: the bridge is a small device, and an answer from before a change never lands after it.</summary>
        public readonly SemaphoreSlim Turn = new(1, 1);
        public volatile Reading Last = Waiting;
        public DateTime Due;
        public TimeSpan Wait;
    }

    private readonly ConfigStore _config;
    private readonly ILogger<HueMonitor> _log;
    private readonly Func<string, TrueNasRpc.Trust, HttpMessageHandler> _handler;
    private readonly Func<string, CancellationToken, Task<TrueNasTestResult>> _certificate;
    private readonly byte[] _key = RandomNumberGenerator.GetBytes(32);
    private readonly SemaphoreSlim _pairing = new(1, 1);
    private readonly Lock _lock = new();
    private Link? _link;
    private bool _read;

    internal TimeSpan PollEvery { get; init; } = TimeSpan.FromSeconds(3);
    internal TimeSpan Limit { get; init; } = TimeSpan.FromSeconds(5);
    /// <summary>How long a change waits for its turn, later it is not sent, and how long its answer waits for the lights to be
    /// read again. With <see cref="Limit"/> for the change itself that is less than the 10 seconds after which the panel gives up.</summary>
    internal TimeSpan TurnLimit { get; init; } = TimeSpan.FromSeconds(3);
    internal TimeSpan ReadbackLimit { get; init; } = TimeSpan.FromSeconds(1);

    public HueMonitor(ConfigStore config, ILogger<HueMonitor> log) : this(config, log,
        (pin, trust) => TrueNasRpc.PinnedHandler(pin, Dns.GetHostAddressesAsync, trust),
        (host, ct) => TrueNasMonitor.ReadPinAsync(new TrueNasServer { Host = host, Port = 443 }, Dns.GetHostAddressesAsync, ct)) { }

    internal HueMonitor(ConfigStore config, ILogger<HueMonitor> log, Func<string, TrueNasRpc.Trust, HttpMessageHandler> handler, Func<string, CancellationToken, Task<TrueNasTestResult>> certificate)
    {
        _config = config;
        _log = log;
        _handler = handler;
        _certificate = certificate;
    }

    // ---------------------------------------------------------------- the key

    /// <summary>
    /// config.json.hue-bridge.json next to config.json, readable by this user only. Always named after its settings file, so two
    /// agents with their settings in one folder do not share a bridge.
    /// </summary>
    internal string GrantPath => Path.GetFullPath(_config.Path) + ".hue-bridge.json";

    /// <summary>The key kept in the file; null when there is no such file, or it is something else. Throws when it can't be read.</summary>
    private Grant? Saved()
    {
        try
        {
            var g = JsonSerializer.Deserialize<Grant>(File.ReadAllText(GrantPath));
            return g is { Host: not null, Key.Length: > 0 } && MqttConfig.CleanFingerprint(g.Fingerprint) is { } pin ? g with { Fingerprint = pin } : null;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or JsonException) { return null; }
    }

    /// <summary>Whether the file for the key may be replaced or deleted: there is none, or it holds a key. An agent can be
    /// started with a settings file of any name, also this one.</summary>
    private bool GrantIsOurs() => Saved() is not null || !File.Exists(GrantPath);

    private Link? Current()
    {
        lock (_lock)
        {
            if (_read) return _link;
            try
            {
                if (Saved() is { } g) _link = Open(g);
                _read = true;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // locked for a moment: read on the next ask
            return _link;
        }
    }

    private Link Open(Grant g)
    {
        var trust = new TrueNasRpc.Trust();
        var http = new HttpClient(_handler(g.Fingerprint, trust)) { MaxResponseContentBufferSize = MaxAnswer, Timeout = Timeout.InfiniteTimeSpan }; // each request has its own deadline
        http.DefaultRequestHeaders.UserAgent.ParseAdd("NikoDeck/" + AppPaths.Version);
        return new(g, http, trust);
    }

    /// <summary>Saves the new bridge, or forgets the one there was. Its old connection is closed.</summary>
    private void Keep(Link? link)
    {
        lock (_lock)
        {
            if (link is null) { if (GrantIsOurs()) File.Delete(GrantPath); }
            else if (!GrantIsOurs()) throw new IOException("the file for the key is not NikoDeck's");
            else
            {
                var temp = $"{GrantPath}.{Guid.NewGuid():N}.tmp"; // a name of its own: nothing else is replaced
                try
                {
                    using (var file = AppPaths.CreateNewPrivate(temp))
                    {
                        file.Write(JsonSerializer.SerializeToUtf8Bytes(link.Grant));
                        file.Flush(flushToDisk: true);
                    }
                    File.Move(temp, GrantPath, overwrite: true);
                }
                catch { File.Delete(temp); throw; }
            }
            var old = _link;
            (_link, _read) = (link, true);
            old?.Http.Dispose();
        }
    }

    public bool Paired => Current() is not null;
    internal HuePairing Pairing() => new(Paired, Current()?.Grant.Host, null);

    /// <summary>
    /// Settings › Connect: reads the certificate of the bridge at the typed address, then asks for a key over a connection
    /// that takes that certificate only. The bridge gives one within 30 seconds of a press of its button. The bridge there
    /// was stays until the new one has listed its lights.
    /// </summary>
    internal async Task<HuePairing> Pair(string? typed, CancellationToken ct)
    {
        HuePairing Failed(string kind) => Pairing() with { ErrorKind = kind };
        if (MqttConfig.CleanHost(typed) is not { } host) return Failed(Unreachable);
        if (KlipperConfig.IsPublicLiteral(host)) return Failed(NotLocal);
        await _pairing.WaitAsync(ct);
        Link? link = null;
        try
        {
            if (!GrantIsOurs()) // before the bridge gives out a key that could not be kept
            {
                _log.LogWarning("hue: not connected, {File} is another file, not the bridge's key; move it away first", Path.GetFileName(GrantPath));
                return Failed(Unreachable);
            }
            var seen = await _certificate(host, ct);
            if (seen.Fingerprint is not { } pin) return Failed(seen.ErrorKind == NotLocal ? NotLocal : Unreachable);
            link = Open(new(host, pin, ""));
            // no name of this computer: the bridge shows this one to everyone who uses it
            var (key, error) = HueReport.Granted(await Ask(link, HttpMethod.Post, "api", """{"devicetype":"phonebox#computer"}""", ct));
            if (key is null) return Failed(error == HueReport.LinkButton ? Button : NotBridge);
            link.Http.Dispose();
            link = Open(new(host, pin, key));
            HueReport.Parse(await Ask(link, HttpMethod.Get, "clip/v2/resource/light", null, ct)); // a bridge too old for this API has none
            Keep(link);
            link = null;
            return Pairing();
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            var kind = link is null ? Unreachable : KindOf(e, link);
            _log.LogInformation("hue: not connected ({Kind})", kind); // never the address
            return Failed(kind);
        }
        finally
        {
            link?.Http.Dispose();
            _pairing.Release();
        }
    }

    internal async Task Disconnect(CancellationToken ct)
    {
        await _pairing.WaitAsync(ct); // else a Connect under way would bring the bridge back
        try { Keep(null); } finally { _pairing.Release(); }
    }

    // ---------------------------------------------------------------- the lights

    private static bool Shown(AgentConfig c) => c.Lights.Enabled && PanelWidgets.OnEnabledPages(c, LightsMonitor.WidgetType).Any();
    private static bool ShowsLight(WidgetConfig w, HueLight l) => (w.Str("light") ?? "").Trim() is not { Length: > 0 } name || string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// What one phone gets: the lights its own Lights widgets show. While the bridge has not answered or fails, one row
    /// stands for all of them, since their names are not known or no longer sure.
    /// </summary>
    internal IReadOnlyList<LightStatus> ForPhone(AgentConfig c, string? deviceId)
    {
        if (!c.Lights.Enabled || Current() is not { } link) return [];
        var widgets = PanelWidgets.OnPagesOf(c, deviceId, LightsMonitor.WidgetType).ToList();
        if (widgets.Count == 0) return [];
        var last = link.Last;
        if (last.State != LightsMonitor.Connected) return [new(IdPrefix, "Philips Hue", last.State, last.ErrorKind, null, null, null, "")];
        return last.Lights.Where(l => widgets.Any(w => ShowsLight(w, l)))
            .Select(l => new LightStatus(IdPrefix + l.Id, l.Name, last.State, null, l.On, l.Brightness, l.Temperature, TargetOf(link, l)) { MinTemperature = l.MinTemperature, MaxTemperature = l.MaxTemperature, Colors = l.Colors, Color = l.Color }).ToList();
    }

    /// <summary>Which light of which bridge, of this run of this agent, as <see cref="LightsMonitor.TargetOf"/> does.</summary>
    private string TargetOf(Link link, HueLight l) => Convert.ToHexString(HMACSHA256.HashData(_key, Encoding.UTF8.GetBytes(link.Grant.Fingerprint + "\n" + l.Id)), 0, 8);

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
    }

    internal async Task PollOnce(CancellationToken ct)
    {
        if (Current() is not { } link || !link.Turn.Wait(0, CancellationToken.None)) return; // busy: a change, which reads the lights too
        try
        {
            if (!Shown(_config.Get())) (link.Last, link.Due, link.Wait) = (Waiting, default, default);
            else if (DateTime.UtcNow >= link.Due) await Read(link, ct);
        }
        finally { link.Turn.Release(); }
    }

    private async Task Read(Link link, CancellationToken ct)
    {
        try
        {
            link.Last = new(LightsMonitor.Connected, null, HueReport.Parse(await Ask(link, HttpMethod.Get, "clip/v2/resource/light", null, ct)));
            link.Wait = TimeSpan.Zero;
            link.Due = DateTime.UtcNow + PollEvery;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            var kind = KindOf(e, link);
            if (link.Last.ErrorKind != kind) _log.LogInformation("hue: {Kind}", kind);
            link.Last = new(LightsMonitor.Error, kind, []);
            // a refused key or another certificate does not mend itself
            link.Wait = TimeSpan.FromSeconds(kind == Again ? 60 : Math.Clamp(link.Wait.TotalSeconds * 2, 5, 60));
            link.Due = DateTime.UtcNow + link.Wait;
        }
    }

    /// <summary>The light a change is for, if the asking widget may control it; null otherwise.</summary>
    private static HueLight? Controlled(AgentConfig c, Link link, string? deviceId, string? widget, string id) =>
        c.Lights.Enabled && PanelWidgets.Find(c, deviceId, widget, LightsMonitor.WidgetType) is { } w && w.Bool("control") == true
            ? link.Last.Lights.FirstOrDefault(l => IdPrefix + l.Id == id && ShowsLight(w, l)) : null;

    /// <summary>The same checks as for an Elgato light (<see cref="LightsMonitor.Set"/>), then the change and a new reading.</summary>
    /// <param name="stillAllowed">Asked again after the wait for the bridge: whether the one who asks may still ask.</param>
    /// <returns>Null when the bridge took it, or why not.</returns>
    public async Task<LightsMonitor.Refusal?> Set(string? deviceId, string? widget, string id, bool? on, int? brightness, int? temperature, string? target, ValueRateGate gate, CancellationToken ct,
        Func<bool>? stillAllowed = null, string? color = null)
    {
        if (Current() is not { } link || Controlled(_config.Get(), link, deviceId, widget, id) is not { } light) return LightsMonitor.NotAllowed;
        if (LightChange.From(on, brightness, temperature, light.MinTemperature ?? 1, light.MaxTemperature ?? 0, color) is not { } change || change.Color is not null && !light.Colors) return LightsMonitor.BadValue;
        change = HueReport.For(light, change);
        if (target != TargetOf(link, light)) return LightsMonitor.Changed;
        if (!gate.TryTake("light:" + id)) return LightsMonitor.TooFast;
        if (!await link.Turn.WaitAsync(TurnLimit, ct)) return LightsMonitor.NotTaken;
        try
        {
            // Settings, the bridge, or what a phone or browser may do can have changed while this waited
            var now = _config.GetLive().Config; // first: stillAllowed reads the same settings, from the store's short memory
            if (stillAllowed?.Invoke() == false || !ReferenceEquals(Current(), link) || Controlled(now, link, deviceId, widget, id) is null) return LightsMonitor.NotAllowed;
            var taken = HueReport.Taken(await Ask(link, HttpMethod.Put, "clip/v2/resource/light/" + light.Id, HueReport.Body(change), ct));
            using (var back = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                back.CancelAfter(ReadbackLimit);
                try { await Read(link, back.Token); } // what the bridge made of it
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    // too slow: the next poll reads it, and until then the light is shown as the bridge was told
                    link.Due = DateTime.UtcNow;
                    if (taken)
                        link.Last = link.Last with { Lights = link.Last.Lights.Select(l => l.Id != light.Id ? l
                            : l with { On = change.On ?? l.On, Brightness = change.Brightness ?? l.Brightness, Temperature = change.Temperature ?? (change.Color is null ? l.Temperature : null), Color = change.Color?.Id ?? (change.Temperature is null ? l.Color : null) }).ToList() };
                }
            }
            return taken ? null : LightsMonitor.NotTaken;
        }
        catch (Exception e) when (!ct.IsCancellationRequested)
        {
            _log.LogInformation("hue: change not taken ({Kind})", KindOf(e, link));
            return LightsMonitor.NotTaken;
        }
        finally { link.Turn.Release(); }
    }

    private async Task<string> Ask(Link link, HttpMethod method, string path, string? body, CancellationToken ct)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(Limit);
        var host = link.Grant.Host;
        using var req = new HttpRequestMessage(method, $"https://{(host.Contains(':') ? $"[{host}]" : host)}/{path}");
        if (link.Grant.Key.Length > 0) req.Headers.Add("hue-application-key", link.Grant.Key);
        if (body is not null) req.Content = new StringContent(body, Encoding.UTF8, "application/json");
        using var res = await link.Http.SendAsync(req, limit.Token);
        res.EnsureSuccessStatusCode();
        return await res.Content.ReadAsStringAsync(limit.Token);
    }

    /// <summary>The kind of a failure for the phone and the settings page; never its text, which names the address.</summary>
    private static string KindOf(Exception e, Link link)
    {
        if (e is HttpRequestException { StatusCode: { } status })
            return status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? Again : (int)status is 429 or >= 500 ? Unreachable : NotBridge;
        if (e is JsonException) return NotBridge;
        return TrueNasRpc.KindOf(e, link.Trust, link.Grant.Fingerprint) switch { "pinChanged" => Again, NotLocal => NotLocal, _ => Unreachable };
    }
}
