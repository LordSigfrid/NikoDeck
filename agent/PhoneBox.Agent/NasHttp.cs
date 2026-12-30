using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// JSON requests to one NAS server, shared by the Unraid and the Proxmox reader. The connection goes only to a local
/// address and only to the pinned certificate (<see cref="TrueNasRpc.PinnedHandler"/>), so the key in a request never
/// leaves for anywhere else. A failure becomes a <see cref="TrueNasFailure"/> with a kind, never its text, which names the
/// address; <paramref name="notThis"/> is the kind for an answer that is not this server's API.
/// </summary>
internal sealed class NasHttp(TrueNasServer s, Func<string, CancellationToken, Task<IPAddress[]>> resolve, TrueNasRpc.Trust trust, string notThis, TimeSpan? deadline = null) : IDisposable
{
    /// <summary>The largest answer read: the lists a widget shows stay far below it.</summary>
    internal const int MaxAnswerBytes = 4 * 1024 * 1024;
    private readonly string _pin = s.Fingerprint ?? throw new TrueNasFailure("config");
    private readonly TimeSpan _deadline = deadline ?? TimeSpan.FromSeconds(15);
    // the deadline is per request, in SendAsync: HttpClient.Timeout would stop at the headers, the body being a stream
    private readonly HttpClient _http = new(TrueNasRpc.PinnedHandler(s.Fingerprint ?? throw new TrueNasFailure("config"), resolve, trust)) { Timeout = Timeout.InfiniteTimeSpan };

    internal static Uri Url(TrueNasServer s, string path) => new($"https://{(s.Host!.Contains(':') ? $"[{s.Host}]" : s.Host)}:{s.Port}{path}");

    /// <summary>
    /// Sends one request and answers the parsed reply. <paramref name="refused"/> gives the kind of a status that is no
    /// answer, or null to read its body. The whole request, the answer's body included, has one deadline, and passing it is
    /// a timeout, while the caller's own cancel stays a cancel.
    /// </summary>
    internal async Task<JsonElement> SendAsync(HttpRequestMessage req, Func<HttpResponseMessage, string?> refused, CancellationToken ct)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(_deadline);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.UserAgent.ParseAdd("NikoDeck/" + AppPaths.Version);
        HttpResponseMessage res;
        try { res = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, deadline.Token); }
        catch (Exception e) when (!ct.IsCancellationRequested) { throw Failure(e, deadline); }
        using (res)
        {
            if (refused(res) is { } kind) throw new TrueNasFailure(kind);
            try
            {
                await using var body = await res.Content.ReadAsStreamAsync(deadline.Token);
                using var buffer = new MemoryStream();
                var chunk = new byte[64 * 1024];
                for (int n; (n = await body.ReadAsync(chunk, deadline.Token)) > 0;)
                {
                    if (buffer.Length + n > MaxAnswerBytes) throw new TrueNasFailure("other");
                    buffer.Write(chunk, 0, n);
                }
                using var doc = JsonDocument.Parse(buffer.ToArray());
                return doc.RootElement.Clone();
            }
            catch (JsonException) { throw new TrueNasFailure(notThis); }
            catch (Exception e) when (e is not TrueNasFailure && !ct.IsCancellationRequested) { throw Failure(e, deadline); }
        }
    }

    /// <summary>
    /// The kind of a failed request: past the deadline it is a timeout, whatever the exception (a read stopped by it can come
    /// as an aborted socket); else what the exception says.
    /// </summary>
    private TrueNasFailure Failure(Exception e, CancellationTokenSource deadline) =>
        new(deadline.IsCancellationRequested ? "timeout" : KindOf(e, trust, _pin, notThis));

    /// <summary>The kind of a failed request, as for a TrueNAS connection.</summary>
    internal static string KindOf(Exception e, TrueNasRpc.Trust trust, string? pin, string notThis) =>
        TrueNasRpc.KindOf(e, trust, pin) is var kind && kind == "notTrueNas" ? notThis : kind;

    public void Dispose() => _http.Dispose();
}
