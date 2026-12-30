using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;

namespace PhoneBox.Agent;

/// <summary>
/// The phone mic on Linux: a virtual microphone, "NikoDeck Mic", that apps pick like any other. It is a playback stream of
/// PipeWire's own <c>pw-cat</c> with the media class of a source, so it needs no driver and no module left loaded: it
/// exists while this process runs, and the default microphone is not changed. The sound goes in through its input, and
/// the pipe is kept small, so the sound server's clock paces the writing and no old audio waits in between.
/// </summary>
internal sealed class PipeWireMic : IPcmOutput
{
    public const string Name = "NikoDeck Mic";
    internal const string NodeName = "phonebox_mic";
    /// <summary>10 ms, written at a time.</summary>
    internal const int ChunkMs = 10;
    /// <summary>What waits in the pipe at most: about 20 ms. The usual 64 KB would add a third of a second to every word.</summary>
    internal const int PipeBytes = 4096;
    /// <summary>pw-cat that can't start (no PipeWire, or one too old for these options) says so and exits well within this.</summary>
    private const int StartMs = 400;

    private readonly Process _process;
    private readonly Thread _writer;
    private volatile bool _stopped;
    private volatile bool _faulted;

    public string DeviceName => Name;
    public bool Faulted => _faulted;

    /// <summary>
    /// <c>node.always-process</c>: without it PipeWire suspends the node while no app records. pw-cat would then stop
    /// reading, start later with what was said before, and not notice that its input has ended when the agent dies.
    /// </summary>
    internal static IReadOnlyList<string> Args(int latencyMs, string node = NodeName, string name = Name) =>
    [
        "--playback", "--raw", "--format=s16", $"--rate={ScrcpyAudio.SampleRate}", $"--channels={ScrcpyAudio.Channels}",
        $"--latency={Math.Clamp(latencyMs / 2, 10, 40)}ms", "--target=0",
        "-P", $"{{ media.class=Audio/Source node.name=\"{node}\" node.description=\"{name}\" node.always-process=true application.name=\"NikoDeck\" }}",
        "-",
    ];

    public PipeWireMic(int latencyMs, PcmJitterBuffer buffer) : this("pw-cat", Args(latencyMs), buffer) { }

    internal PipeWireMic(string tool, IReadOnlyList<string> args, PcmJitterBuffer buffer)
    {
        var path = Sh.Which(tool) ?? throw new IOException("The phone mic needs PipeWire and its pw-cat tool (often in the package pipewire-utils or pipewire-bin)");
        var psi = new ProcessStartInfo(path)
        {
            UseShellExecute = false, WorkingDirectory = AppPaths.NeutralCwd,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
        };
        psi.Environment["LC_ALL"] = "C";
        foreach (var a in args) psi.ArgumentList.Add(a);
        _process = Process.Start(psi) ?? throw new IOException("could not start pw-cat");
        try
        {
            string? said = null;
            _process.OutputDataReceived += (_, _) => { };
            _process.ErrorDataReceived += (_, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) said ??= e.Data.Trim(); };
            _process.BeginOutputReadLine(); _process.BeginErrorReadLine();
            if (_process.WaitForExit(StartMs))
            {
                _process.WaitForExit(); // and the rest of what it said
                throw new IOException("PipeWire's pw-cat could not make the microphone" + (said is null ? "" : ": " + said));
            }
            KeepPipeSmall(_process.StandardInput.BaseStream);
        }
        catch { Stop(); throw; }
        _writer = new Thread(() => Write(buffer)) { IsBackground = true, Name = "phone mic", Priority = ThreadPriority.AboveNormal };
        _writer.Start();
    }

    private void Write(PcmJitterBuffer buffer)
    {
        var chunk = new byte[ChunkMs * ScrcpyAudio.BytesPerMs];
        try
        {
            var input = _process.StandardInput.BaseStream;
            while (!_stopped)
            {
                buffer.Read(chunk);
                input.Write(chunk); // waits while the pipe is full: this is what keeps the pace
                input.Flush();
            }
        }
        // pw-cat ended: the sound server was restarted, or this output is being closed
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException) { }
        _faulted = true;
    }

    /// <summary>Why the microphone can't be made here, or null: it is made for a moment and taken away again.</summary>
    public static string? Problem()
    {
        try { using var _ = new PipeWireMic(50, new PcmJitterBuffer()); return null; }
        catch (Exception ex) { return ex.Message; }
    }

    public void Dispose()
    {
        _stopped = true; _faulted = true;
        Stop();
        _writer.Join(1000);
    }

    /// <summary>Killed rather than asked: it has nothing to finish, and a write that waits for it ends at once.</summary>
    private void Stop()
    {
        try { if (!_process.HasExited) { _process.Kill(); _process.WaitForExit(1000); } } catch { }
        try { _process.Dispose(); } catch { }
    }

    // ------------------------------------------------------------ the pipe's size (Linux's fcntl)
    private const int F_SETPIPE_SZ = 1031, F_GETPIPE_SZ = 1032;

    [DllImport("libc", EntryPoint = "fcntl", SetLastError = true)]
    private static extern int Fcntl(SafeHandle fd, int command, nint value);

    internal static int KeepPipeSmall(Stream input)
    {
        if (input is not PipeStream pipe) throw new IOException("pw-cat's input is not a pipe");
        if (Fcntl(pipe.SafePipeHandle, F_SETPIPE_SZ, PipeBytes) < 0) throw new IOException("could not size pw-cat's input: " + Marshal.GetLastPInvokeErrorMessage());
        return Fcntl(pipe.SafePipeHandle, F_GETPIPE_SZ, 0);
    }
}
