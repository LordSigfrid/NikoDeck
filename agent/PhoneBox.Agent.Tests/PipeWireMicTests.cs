#if !WINDOWS
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

/// <summary>The phone mic's virtual microphone on Linux, with a script in place of PipeWire's pw-cat: no sound server is needed.</summary>
public sealed class PipeWireMicTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonebox-pwmic-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private string Tool(string script)
    {
        var path = Path.Combine(_dir, "tool-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(path, "#!/bin/sh\n" + script + "\n");
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return path;
    }

    private static async Task Until(Func<bool> done)
    {
        for (var i = 0; i < 200 && !done(); i++) await Task.Delay(25);
        Assert.True(done());
    }

    [Fact(DisplayName = "It is a microphone by name, processed also while no app records, and never picks a target or the default")]
    public void Arguments()
    {
        var args = PipeWireMic.Args(50);
        Assert.Equal("-", args[^1]); // the sound comes through its input
        Assert.Contains("--target=0", args);
        Assert.Contains("--latency=25ms", args);
        var props = args[args.ToList().IndexOf("-P") + 1];
        foreach (var part in new[] { "media.class=Audio/Source ", "node.description=\"NikoDeck Mic\"", "node.always-process=true" }) Assert.Contains(part, props);
        Assert.Contains("--latency=10ms", PipeWireMic.Args(10));
        Assert.Contains("--latency=40ms", PipeWireMic.Args(500));
    }

    [Fact(DisplayName = "The sound goes in unchanged, silence when there is none, and little of it waits in the pipe")]
    public async Task WritesTheSound()
    {
        if (!OperatingSystem.IsLinux()) return;
        var heard = Path.Combine(_dir, "heard");
        var buffer = new PcmJitterBuffer(10, 500);
        var said = Enumerable.Range(0, 50 * ScrcpyAudio.BytesPerMs).Select(i => (byte)(i % 100 + 1)).ToArray();
        buffer.Write(said);
        // it takes the first 60 ms of sound, then nothing for a while: what is written meanwhile must not pile up
        using (var mic = new PipeWireMic(Tool($"head -c {60 * ScrcpyAudio.BytesPerMs} > '{heard}.part'; mv '{heard}.part' '{heard}'; exec sleep 30"), [], buffer))
        {
            Assert.Equal("NikoDeck Mic", mic.DeviceName);
            await Until(() => File.Exists(heard));
            var got = await File.ReadAllBytesAsync(heard);
            Assert.Equal(said, got[..said.Length]);
            Assert.All(got[said.Length..], b => Assert.Equal(0, b));
            await Task.Delay(300);
            buffer.Write(said);
            await Task.Delay(300);
            Assert.True(buffer.BufferedMs >= 20, $"{buffer.BufferedMs} ms left: the pipe took the rest"); // the usual pipe takes all 50 ms and 290 more
            Assert.False(mic.Faulted);
        }
    }

    [Fact(DisplayName = "When the sound server goes away the output says so, so a new one is made; closing it ends pw-cat")]
    public async Task EndsAndCloses()
    {
        if (!OperatingSystem.IsLinux()) return;
        using (var gone = new PipeWireMic(Tool("sleep 0.7"), [], new PcmJitterBuffer())) await Until(() => gone.Faulted);

        var pid = Path.Combine(_dir, "pid");
        var mic = new PipeWireMic(Tool($"echo $$ > '{pid}'; exec sleep 30"), [], new PcmJitterBuffer()); // it never reads: a write is waiting
        await Until(() => File.Exists(pid) && File.ReadAllText(pid).EndsWith('\n'));
        var proc = "/proc/" + File.ReadAllText(pid).Trim();
        Assert.True(Directory.Exists(proc));
        var took = System.Diagnostics.Stopwatch.StartNew();
        mic.Dispose();
        Assert.True(took.ElapsedMilliseconds < 1500, $"{took.ElapsedMilliseconds} ms");
        Assert.True(mic.Faulted);
        await Until(() => !Directory.Exists(proc));
    }

    [Fact(DisplayName = "Without PipeWire it says what is missing, in pw-cat's own words when it started")]
    public void SaysWhy()
    {
        if (!OperatingSystem.IsLinux()) return;
        Assert.Contains("needs PipeWire", Assert.Throws<IOException>(() => new PipeWireMic("no-such-pw-cat", [], new PcmJitterBuffer())).Message);
        var refused = Tool("echo 'error: pw_context_connect() failed: Host is down' >&2; exit 1");
        Assert.EndsWith("Host is down", Assert.Throws<IOException>(() => new PipeWireMic(refused, [], new PcmJitterBuffer())).Message);
    }

    [Fact(DisplayName = "On Linux the output is the agent's own microphone, whatever playback device the settings name")]
    public void OutputName()
    {
        var c = new PhoneMicConfig { Endpoint = " Speakers " };
        Assert.Equal(OperatingSystem.IsLinux() ? "NikoDeck Mic" : "Speakers", PhoneMic.OutputName(c));
        Assert.Equal(OperatingSystem.IsLinux() ? "NikoDeck Mic" : "", PhoneMic.OutputName(new() { Endpoint = "" }));
    }

    [Fact(DisplayName = "Set up on Linux looks for no cable: it turns the mic on, or says why PipeWire can't and changes nothing")]
    public async Task SetUp()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{}");
        var store = new ConfigStore(path);
        byte[] server = [1, 2, 3];
        var sha = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(server));
        var fetched = 0;
        Task<PhoneDeviceSetup.Result> Run(string? problem) => PhoneDeviceSetup.SetupMicAsync(store, () => [], (_, _) => { fetched++; return Task.FromResult(server); }, sha, CancellationToken.None, () => problem);

        var no = await Run("no PipeWire here");
        Assert.Equal((false, "no PipeWire here", 0, false), (no.Ok, no.Message, fetched, store.Get().PhoneMic.Enabled));
        var yes = await Run(null);
        Assert.True(yes.Ok, yes.Message);
        Assert.Contains("\"NikoDeck Mic\"", yes.Message);
        Assert.DoesNotContain("CABLE", yes.Message);
        Assert.Equal((1, true), (fetched, store.Get().PhoneMic.Enabled));

        // the official file put next to the settings by hand is used, as the mic itself would
        File.Delete(PhoneDeviceSetup.ManagedServerPath(store));
        File.WriteAllBytes(Path.Combine(_dir, "scrcpy-server"), server);
        Assert.True((await Run(null)).Ok);
        Assert.Equal((1, null), (fetched, store.Get().PhoneMic.ServerPath));
        // with a broken one in the place that comes first, it is named, or the mic would take the broken one
        File.WriteAllBytes(PhoneDeviceSetup.ManagedServerPath(store), [9]);
        Assert.True((await Run(null)).Ok);
        Assert.Equal((1, Path.Combine(_dir, "scrcpy-server")), (fetched, store.Get().PhoneMic.ServerPath));
    }
}
#endif
