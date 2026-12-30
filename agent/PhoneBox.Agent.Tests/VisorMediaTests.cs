using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

/// <summary>The Visor widget's background media goes through the wallpaper's upload path (<see cref="MediaStore"/>),
/// with pictures, GIFs and short videos allowed.</summary>
public sealed class VisorMediaTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("phonebox-visor-").FullName;
    public void Dispose() { try { Directory.Delete(_dir, true); } catch { } }

    private static readonly byte[] Gif = [(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', 1, 0, 1, 0];
    private static readonly byte[] Mp4 = [0, 0, 0, 0x18, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'i', (byte)'s', (byte)'o', (byte)'m', 0, 0, 2, 0];
    private static readonly byte[] Mov = [0, 0, 0, 0x14, (byte)'f', (byte)'t', (byte)'y', (byte)'p', (byte)'q', (byte)'t', (byte)' ', (byte)' ', 0, 0, 0, 0];
    private static readonly byte[] Webm = [0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x86, 0x81, 0x01, 0x42, 0x82, 0x84, (byte)'w', (byte)'e', (byte)'b', (byte)'m'];
    private static readonly byte[] Mkv = [0x1A, 0x45, 0xDF, 0xA3, 0x9F, 0x42, 0x82, 0x88, (byte)'m', (byte)'a', (byte)'t', (byte)'r', (byte)'o', (byte)'s', (byte)'k', (byte)'a'];
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0x0D];

    [Theory]
    [InlineData("gif", "image/gif")]
    [InlineData("mp4", "video/mp4")]
    [InlineData("webm", "video/webm")]
    [InlineData("png", "image/png")]
    public void PicturesGifsAndVideosAreKeptWithTheirType(string kind, string type)
    {
        var bytes = kind switch { "gif" => Gif, "mp4" => Mp4, "webm" => Webm, _ => Png };
        var store = new VisorMediaStore(_dir);
        Assert.Null(store.Save(bytes));
        var (read, contentType) = store.Read()!.Value;
        Assert.Equal(bytes, read);
        Assert.Equal(type, contentType);
        Assert.Equal(MediaStore.ContentRevision(bytes), store.Revision());
        Assert.True(File.Exists(Path.Combine(_dir, "visor-media." + kind)));
    }

    [Fact]
    public void ANewUploadReplacesTheOtherFormatAndRemovingLeavesNone()
    {
        var store = new VisorMediaStore(_dir);
        Assert.Null(store.Save(Mp4));
        var first = store.Revision();
        Assert.Null(store.Save(Gif));
        Assert.NotEqual(first, store.Revision());
        Assert.False(File.Exists(Path.Combine(_dir, "visor-media.mp4")));
        Assert.Equal("image/gif", store.Read()!.Value.ContentType);
        Assert.Null(store.Remove());
        Assert.Null(store.Read());
        Assert.Null(store.Revision());
    }

    [Fact]
    public void ItIsKeptApartFromTheWallpaper()
    {
        var media = new VisorMediaStore(_dir);
        var wallpaper = new WallpaperStore(_dir);
        Assert.Null(wallpaper.Save(Png));
        Assert.Null(media.Save(Mp4));
        Assert.Equal("image/png", wallpaper.Read()!.Value.ContentType);
        Assert.Null(media.Remove());
        Assert.NotNull(wallpaper.Read()); // removing the media leaves the wallpaper alone
    }

    [Fact]
    public void OtherFilesAreRefused()
    {
        var store = new VisorMediaStore(_dir);
        Assert.Contains("MP4 or WEBM", store.Save(Mov));     // a QuickTime movie: not every WebView plays it
        Assert.Contains("MP4 or WEBM", store.Save(Mkv));     // Matroska that is not WebM
        Assert.Contains("MP4 or WEBM", store.Save("<svg/>"u8.ToArray()));
        Assert.Contains("empty", store.Save([]));
        Assert.Null(store.Read());
        // the wallpaper still takes pictures only
        Assert.Contains("Only JPEG, PNG or WEBP", new WallpaperStore(_dir).Save(Gif));
    }

    private static byte[] Ftyp(string brand)
    {
        var b = new byte[16];
        b[3] = 0x10;
        "ftyp"u8.CopyTo(b.AsSpan(4));
        System.Text.Encoding.ASCII.GetBytes(brand).CopyTo(b, 8);
        return b;
    }

    [Theory]
    [InlineData("isom")]
    [InlineData("mp42")]
    [InlineData("avc1")]
    [InlineData("M4V ")]
    [InlineData("dash")]
    public void Mp4VideoBrandsAreTaken(string brand)
    {
        var store = new VisorMediaStore(_dir);
        Assert.Null(store.Save(Ftyp(brand)));
        Assert.Equal("video/mp4", store.Read()!.Value.ContentType);
    }

    [Theory]
    [InlineData("heic")] // an iPhone photo
    [InlineData("avif")]
    [InlineData("M4A ")] // audio
    [InlineData("3gp4")]
    [InlineData("qt  ")]
    public void OtherIsoMediaIsRefused(string brand)
    {
        var store = new VisorMediaStore(_dir);
        Assert.Contains("MP4 or WEBM", store.Save(Ftyp(brand)));
        Assert.Null(store.Read());
    }

    [Fact]
    public void TheTooLargeMessageIsTheOneASaveGives()
    {
        Assert.Equal(new VisorMediaStore(_dir).Save(null), new VisorMediaStore(_dir).TooLargeMessage);
        Assert.Equal("The picture is larger than 4 MB", new WallpaperStore(_dir).TooLargeMessage);
    }

    [Fact]
    public void APictureHasALowerLimitThanAVideo()
    {
        var store = new VisorMediaStore(_dir);
        Assert.Equal(VisorMediaStore.MaxVideoBytes, store.Limit);
        Assert.Equal(WallpaperStore.MaxBytes, new WallpaperStore(_dir).Limit);

        var bigGif = new byte[VisorMediaStore.MaxImageBytes + 1];
        Gif.CopyTo(bigGif, 0);
        Assert.Contains("GIF file may be up to 8 MB", store.Save(bigGif));
        Assert.Null(store.Read());

        var bigVideo = new byte[VisorMediaStore.MaxImageBytes + 1];
        Mp4.CopyTo(bigVideo, 0);
        Assert.Null(store.Save(bigVideo)); // the same size is fine for a video
        Assert.Contains("larger than 20 MB", store.Save(null));
    }

    [Fact]
    public async Task ReadBoundedStopsAtTheStoresLimit()
    {
        var limit = new VisorMediaStore(_dir).Limit;
        Assert.Null(await MediaStore.ReadBounded(new MemoryStream(new byte[limit + 1]), limit));
        Assert.Equal(limit, (await MediaStore.ReadBounded(new MemoryStream(new byte[limit]), limit))!.Length);
    }

    [Fact]
    public void ThePhoneGetsTheRevisionAndMayReadTheFileButNotUploadIt()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{}");
        var cfg = new ConfigStore(path).Get();
        var json = JsonSerializer.Serialize(cfg.ToPublic(visorMediaRev: 9019088123725100163), ConfigStore.WriteOpts);
        using var doc = JsonDocument.Parse(json);
        Assert.Equal("9019088123725100163", doc.RootElement.GetProperty("visorMediaRev").GetString());

        var none = JsonSerializer.Serialize(cfg.ToPublic(), ConfigStore.WriteOpts);
        using var noneDoc = JsonDocument.Parse(none);
        Assert.True(!noneDoc.RootElement.TryGetProperty("visorMediaRev", out var rev) || rev.ValueKind == JsonValueKind.Null);

        Assert.True(Lan.AllowedOverLan(new PathString("/api/visor-media")));
        Assert.False(Lan.AllowedOverLan(new PathString("/api/settings/visor-media")));
    }

    private const string UsbKey = "usb-key-0123456789abcdef0123456789abcdef";
    private const string WifiKey = "wifi-key-0123456789abcdef0123456789abcdef";
    private const string HookKey = "hook-key-0123456789abcdef0123456789abcdef";

    /// <summary>The status the real gate answers with, or 200 when it lets the request through to its route.</summary>
    private static async Task<int> Gate(RequestGate gate, int port, string method, string path, string? key)
    {
        var ctx = new DefaultHttpContext();
        ctx.Connection.LocalPort = port;
        ctx.Request.Scheme = "https";
        ctx.Request.Method = method;
        ctx.Request.Path = path;
        if (key is not null) ctx.Request.Headers.Authorization = "Bearer " + key;
        var passed = false;
        await gate.InvokeAsync(ctx, () => { passed = true; return Task.CompletedTask; });
        return passed ? 200 : ctx.Response.StatusCode;
    }

    [Theory]
    [InlineData(3, null)]     // Wi-Fi without the key
    [InlineData(3, "wrong")]
    [InlineData(3, HookKey)]  // the webhook key opens webhooks only
    [InlineData(2, null)]     // USB without the key
    [InlineData(2, "wrong")]
    public async Task TheMediaIsRefusedLikeTheWallpaper(int port, string? key)
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{\"lan\":{\"enabled\":true,\"token\":\"" + WifiKey + "\",\"webhookToken\":\"" + HookKey + "\"}}");
        var usb = new UsbLink(2, "pin");
        usb.SetKey("serial1", UsbKey);
        var gate = new RequestGate(1, [], usb, 3, new ConfigStore(path), _ => false, NullLogger.Instance);

        var wallpaper = await Gate(gate, port, "GET", "/api/wallpaper", key);
        Assert.NotEqual(200, wallpaper);
        Assert.Equal(wallpaper, await Gate(gate, port, "GET", "/api/visor-media", key));
        foreach (var method in new[] { "POST", "DELETE" })
            Assert.Equal(await Gate(gate, port, method, "/api/settings/wallpaper", key),
                await Gate(gate, port, method, "/api/settings/visor-media", key));
    }

    [Fact]
    public void WithTheKeyThePhoneMayReadTheMediaButNotChangeIt()
    {
        // the decision the gate makes for a Wi-Fi request: the whole gate would go on to register the phone
        var lan = new LanConfig { Enabled = true, Token = WifiKey };
        foreach (var path in new[] { "/api/wallpaper", "/api/visor-media" })
            Assert.Equal(Lan.LanAccess.Phone, Lan.AuthorizeRequest(lan, "GET", path, "", "Bearer " + WifiKey, null));
        foreach (var path in new[] { "/api/settings/wallpaper", "/api/settings/visor-media" })
            Assert.Equal(Lan.LanAccess.Denied, Lan.AuthorizeRequest(lan, "POST", path, "", "Bearer " + WifiKey, null));
    }

    [Fact]
    public async Task UploadingMovesTheSettingsVersionAndATooLargeBodyIsNotRead()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, "{}");
        var cfg = new ConfigStore(path);
        var store = new VisorMediaStore(_dir);

        var ctx = new DefaultHttpContext();
        ctx.Request.Body = new MemoryStream(Mp4);
        ctx.Request.Headers["X-Config-Version"] = cfg.VersionText;
        var before = cfg.Version;
        var ok = await Program.UploadVisorMediaAsync(ctx.Request, cfg, store);
        Assert.Equal(200, Assert.IsAssignableFrom<IStatusCodeHttpResult>(ok).StatusCode);
        Assert.NotEqual(before, cfg.Version);
        Assert.True(File.Exists(Path.Combine(_dir, "visor-media.mp4")));

        ctx = new DefaultHttpContext();
        ctx.Request.ContentLength = VisorMediaStore.MaxVideoBytes + 1L;
        ctx.Request.Body = new MemoryStream(Gif); // never read
        var large = await Program.UploadVisorMediaAsync(ctx.Request, cfg, store);
        Assert.Equal(400, Assert.IsAssignableFrom<IStatusCodeHttpResult>(large).StatusCode);
        Assert.Equal(0, ctx.Request.Body.Position);
        Assert.Equal("video/mp4", store.Read()!.Value.ContentType);
    }

    [Fact]
    public void TheMediaFileIsServedCachedOnlyUnderItsOwnRevision()
    {
        var store = new VisorMediaStore(_dir);
        var res = new DefaultHttpContext().Response;
        Assert.IsType<NotFound>(Program.VisorMediaFile(store, res, null));
        Assert.Null(store.Save(Mp4));
        var file = Assert.IsType<FileContentHttpResult>(Program.VisorMediaFile(store, res, store.Revision().ToString()));
        Assert.Equal("video/mp4", file.ContentType);
        Assert.Equal("private, max-age=31536000, immutable", res.Headers.CacheControl.ToString());
        Assert.Equal("nosniff", res.Headers.XContentTypeOptions.ToString());
        res = new DefaultHttpContext().Response;
        Program.VisorMediaFile(store, res, "42");
        Assert.Equal("no-store", res.Headers.CacheControl.ToString());
        using (new FileStream(Path.Combine(_dir, "visor-media.mp4"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(503, Assert.IsType<StatusCodeHttpResult>(Program.VisorMediaFile(store, res, null)).StatusCode);
    }

    /// <summary>A config.json as 1.0.3 wrote it: the visor page, its options and the video beside it.</summary>
    [Fact]
    public void AConfigFrom103KeepsItsVisorPageAndVideo()
    {
        var path = Path.Combine(_dir, "config.json");
        File.WriteAllText(path, """
            {"pages":[{"id":"visor","title":"Visor","icon":"🌡️","enabled":true,"widgets":[{"id":"w1","type":"visor","x":0,"y":0,"w":12,"h":6,
            "options":{"metrics":["gputemp","cputemp"],"cycle":8,"background":"media","dim":30,"accent":"#00afff","tempWarm":55,"tempHot":75,"loadWarm":60,"loadHot":85}}]}]}
            """);
        File.WriteAllBytes(Path.Combine(_dir, "visor-media.mp4"), Mp4);
        var store = new VisorMediaStore(_dir);
        var cfg = new ConfigStore(path).Get();
        var json = JsonSerializer.Serialize(cfg.ToPublic(visorMediaRev: store.Revision()), ConfigStore.WriteOpts);
        using var doc = JsonDocument.Parse(json);
        var page = doc.RootElement.GetProperty("pages").EnumerateArray().Single(p => p.GetProperty("id").GetString() == "visor");
        var widget = page.GetProperty("widgets")[0];
        Assert.Equal("visor", widget.GetProperty("type").GetString());
        var options = widget.GetProperty("options");
        Assert.Equal(["gputemp", "cputemp"], options.GetProperty("metrics").EnumerateArray().Select(m => m.GetString()!));
        Assert.Equal("media", options.GetProperty("background").GetString());
        Assert.Equal(30, options.GetProperty("dim").GetInt32());
        Assert.Equal("#00afff", options.GetProperty("accent").GetString());
        Assert.Equal(75, options.GetProperty("tempHot").GetInt32());
        Assert.NotNull(doc.RootElement.GetProperty("visorMediaRev").GetString());
        Assert.Equal("video/mp4", store.Read()!.Value.ContentType);
    }
}
