using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

/// <summary>
/// An issue as the phone gets it: its key, summary, status and priority names and due date ("2026-12-31", null without one).
/// Never its description, comments, people or address.
/// </summary>
public sealed record JiraIssue(string Key, string Summary, string? Status, string? Priority, string? Due);

/// <summary>
/// Connected: the last reading worked. ErrorKind: "setup" (something is missing in Settings), "refused" (the service refused
/// the token) or "failed" (no usable answer; the agent tries again), else null. Updated: when the issues were read (ms).
/// </summary>
public sealed record JiraSnapshot(bool Connected, string? ErrorKind, long? Updated, IReadOnlyList<JiraIssue> Issues);

/// <summary>What one Task board gets; canOpen is that widget's own option. List: which account's issues these are, a random id that a tap sends back.</summary>
public sealed record JiraBoard(bool Enabled, bool CanOpen, JiraSnapshot Snapshot, string? List = null);

/// <summary>
/// What <see cref="JiraMonitor"/> and <see cref="LinearMonitor"/> share: they read the issues that are assigned to the user
/// and not done, for the Task board widgets with their source. Only while the service is on in Settings and such a widget is
/// on an enabled page, every <see cref="PollEvery"/>, one reading however many phones ask. Everything stays in memory; a
/// phone request only reads the last snapshot. After the service refuses the token nothing is sent until the account changes.
/// </summary>
public abstract class IssueMonitor : BackgroundService
{
    internal const int MaxIssues = 200;
    /// <summary>A service may put fewer issues on a page than asked for: the requests of one reading are limited as well.</summary>
    internal const int MaxPages = 5;
    internal static readonly TimeSpan PollEvery = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan LongestWait = TimeSpan.FromDays(1);

    /// <param name="Priority">Sorts issues with the same due date, lowest first.</param>
    /// <param name="Link">The issue's own page. It stays here.</param>
    private protected sealed record Found(JiraIssue Issue, int Priority, Uri? Link);

    /// <param name="Next">Where the next page starts, null on the last one.</param>
    private protected sealed record Page(IEnumerable<Found?> Issues, string? Next);

    private sealed record Published(JiraSnapshot Value, string? Account, string? List, IReadOnlyDictionary<string, Uri> Links);

    private static readonly Dictionary<string, Uri> NoLinks = [];

    private readonly string _source;
    private readonly ConfigStore _config;
    private readonly ILogger _log;
    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private volatile Published _published = Nothing(null, null);
    private string? _account;
    private string? _list; // a new one for each account, so a tap on an older list opens nothing
    private string? _refused; // the account the service refused: it stays refused when the service is turned off and on
    private DateTimeOffset _nextPoll = DateTimeOffset.MinValue;
    private readonly Dictionary<string, DateTimeOffset> _asked = []; // until when each account was asked to wait, by its hash: it holds when the service is turned off and on
    private int _failures;

    /// <summary>Test seam: opens an issue's page on this computer.</summary>
    internal Action<Uri> Opener { get; init; } = FeedMonitor.OpenInBrowser;

    private protected IssueMonitor(string source, ConfigStore config, ILogger log, HttpMessageHandler handler, TimeProvider time)
    {
        _source = source;
        _config = config;
        _log = log;
        _time = time;
        _http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20), MaxResponseContentBufferSize = 4 * 1024 * 1024 };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("NikoDeck/" + AppPaths.Version);
    }

    /// <summary>No redirects: the token goes to the service's own address and nowhere else.</summary>
    private protected static HttpMessageHandler Handler() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };

    private protected abstract bool Enabled(AgentConfig c);

    /// <summary>Everything in Settings that decides whose issues these are, the token too. Another value starts over.</summary>
    private protected abstract string? AccountOf(AgentConfig c);

    /// <summary>Whether Settings has all that a request needs.</summary>
    private protected abstract bool Ready(AgentConfig c);

    /// <summary>What a reading needs before its first page.</summary>
    private protected virtual Task Prepare(AgentConfig c, CancellationToken ct) => Task.CompletedTask;

    /// <summary>One request for one page of the issues.</summary>
    private protected abstract Task<Page> Ask(AgentConfig c, string? after, CancellationToken ct);

    /// <summary>The service was turned off or the account changed.</summary>
    private protected virtual void Forget() { }

    private static JiraSnapshot Empty(string? errorKind) => new(false, errorKind, null, []);

    private static Published Nothing(string? errorKind, string? account) => new(Empty(errorKind), account, null, NoLinks);

    internal static bool Wanted(AgentConfig c, string source) => PanelWidgets.OnEnabledPages(c, TrelloMonitor.WidgetType).Any(w => w.Str("source") == source);

    private bool IsOn(AgentConfig c) => Enabled(c) && Wanted(c, _source);

    private bool IsActive(string account) => _config.Get() is var c && IsOn(c) && AccountOf(c) == account;

    /// <summary>The last answer for the Task board this phone names as "page/widget", null when it is not one with this source; never asks the service.</summary>
    public JiraBoard? Board(string? deviceId, string? widget) => Board(_config.Get(), _published, deviceId, widget);

    private JiraBoard? Board(AgentConfig c, Published published, string? deviceId, string? widget)
    {
        if (PanelWidgets.Find(c, deviceId, widget, TrelloMonitor.WidgetType) is not { } w || w.Str("source") != _source) return null;
        var enabled = Enabled(c);
        var current = enabled && published.Account == AccountOf(c);
        return new(enabled, w.Bool("openIssue") == true, current ? published.Value : Empty(null), current ? published.List : null);
    }

    /// <summary>
    /// Opens an issue of the current list in this computer's browser, for a widget with its own option on. The phone names the
    /// issue only. False when it is not allowed, not in the list, tapped on a list of another account or did not work.
    /// </summary>
    public bool Open(string? deviceId, string? widget, string? key, string? list)
    {
        var published = _published; // one read: the list and its links belong together
        if (Board(_config.Get(), published, deviceId, widget) is not { Enabled: true, CanOpen: true, List: { } current } || current != list
            || key is null || !published.Links.TryGetValue(key, out var link)) return false;
        try { Opener(link); }
        catch (Exception ex) { _log.LogWarning("{Source}: could not open an issue: {Msg}", _source, ex.GetType().Name); return false; }
        _log.LogInformation("{Source} issue opened from the phone", _source);
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            await Tick(ct);
            try { await Task.Delay(TimeSpan.FromSeconds(5), _time, ct); } catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>One turn of the loop: start, stop or switch account, and read when a reading is due.</summary>
    internal async Task Tick(CancellationToken ct)
    {
        foreach (var (old, end) in _asked) if (end <= _time.GetUtcNow()) _asked.Remove(old);
        var c = _config.Get();
        if (!IsOn(c))
        {
            Reset(null);
            return;
        }
        var account = AccountOf(c);
        if (account != _account) Reset(account);
        if (account is null || !Ready(c))
        {
            _published = Nothing("setup", account);
            return;
        }
        if (_refused == account)
        {
            _published = Nothing("refused", account);
            return;
        }
        if (_time.GetUtcNow() < _nextPoll || (_asked.TryGetValue(Hash(account), out var until) && _time.GetUtcNow() < until)) return;
        try
        {
            // null: turned off, the widget removed or another account while it read: the next turn starts over
            if (await Read(c, account, ct) is not { } found || !IsActive(account)) return;
            var end = _time.GetUtcNow();
            _published = new(new(true, null, end.ToUnixTimeMilliseconds(), found.Select(f => f.Issue).ToList()), account, _list,
                found.Where(f => f.Link is not null).ToDictionary(f => f.Issue.Key, f => f.Link!, StringComparer.Ordinal));
            _failures = 0;
            _nextPoll = end + PollEvery;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            var answer = ex as IssueAnswerException;
            // only a request with the token can have it refused
            var refused = answer is { WithToken: true, Status: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden };
            // it counts even when the service was turned off meanwhile: turning it on again must not send that token again,
            // and its issues are gone for whoever turns it on before the next turn
            if (refused) (_refused, _published) = (account, Nothing("refused", account));
            if (answer?.RetryAfter is { } asked) _asked[Hash(account)] = _time.GetUtcNow() + RetryDelay(_failures + 1, asked);
            if (!IsActive(account)) return;
            _failures++;
            _nextPoll = _time.GetUtcNow() + RetryDelay(_failures, answer?.RetryAfter);
            // after any failure but a refusal the last issues stay, marked as not current
            if (!refused) _published = _published with { Value = _published.Value with { Connected = false, ErrorKind = "failed" } };
            // never the account, an issue or the service's own words
            _log.LogInformation("{Source}: {Msg}", _source, answer is null ? ex.GetType().Name : "HTTP " + (int)answer.Status);
        }
    }

    /// <summary>1 minute, then 2, 4, 8 and 15; all of the wait the service asks for when that is longer, up to a day.</summary>
    internal static TimeSpan RetryDelay(int failures, TimeSpan? asked)
    {
        var own = SteamMonitor.RateLimitDelay(failures, null);
        return asked is { } wait && wait > own ? (wait < LongestWait ? wait : LongestWait) : own;
    }

    /// <summary>A token that was replaced in Settings is not kept for a wait.</summary>
    private static string Hash(string account) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account)));

    private void Reset(string? account)
    {
        if (account != _account) _list = Guid.NewGuid().ToString("N");
        _account = account;
        _failures = 0;
        _nextPoll = DateTimeOffset.MinValue;
        _published = Nothing(null, account);
        Forget();
    }

    private async Task<List<Found>?> Read(AgentConfig c, string account, CancellationToken ct)
    {
        await Prepare(c, ct);
        var found = new Dictionary<string, Found>(StringComparer.Ordinal);
        string? next = null;
        for (var page = 0; page < MaxPages && found.Count < MaxIssues; page++)
        {
            // checked before each request with the token: once the service is turned off, nothing more is asked
            if (!IsActive(account)) return null;
            var answer = await Ask(c, next, ct);
            foreach (var issue in answer.Issues)
                if (issue is not null && found.Count < MaxIssues) found.TryAdd(issue.Issue.Key, issue);
            if (string.IsNullOrEmpty(answer.Next) || answer.Next == next) break;
            next = answer.Next;
        }
        // soonest due first and issues without a date last, then by priority; ties keep the service's order
        return found.Values.OrderBy(f => f.Issue.Due ?? "9999-99-99", StringComparer.Ordinal).ThenBy(f => f.Priority).ToList();
    }

    /// <summary>Sends one request and gives its JSON; an answer other than a success is an <see cref="IssueAnswerException"/>.</summary>
    private protected async Task<JsonObject?> Send(HttpRequestMessage request, bool withToken, CancellationToken ct)
    {
        using var response = await _http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
        {
            var wait = response.Headers.RetryAfter;
            throw new IssueAnswerException(response.StatusCode, wait?.Delta ?? wait?.Date - _time.GetUtcNow(), withToken);
        }
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct)) as JsonObject;
    }

    private protected static string? Text(JsonNode? value) => value is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>The name of a status or a priority.</summary>
    private protected static string? Name(JsonNode? value) => value is JsonObject o ? TrelloMonitor.Clean(Text(o["name"])) : null;

    private protected static string? Due(JsonNode? value) =>
        DateOnly.TryParseExact(Text(value), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : null;
}

internal sealed class IssueAnswerException(HttpStatusCode status, TimeSpan? retryAfter, bool withToken) : Exception
{
    public HttpStatusCode Status { get; } = status;
    public TimeSpan? RetryAfter { get; } = retryAfter;
    public bool WithToken { get; } = withToken;
}
