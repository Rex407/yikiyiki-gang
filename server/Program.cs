using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.Extensions.Caching.Memory;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);
var port = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(port)) builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
builder.WebHost.ConfigureKestrel(k => k.Limits.MaxRequestBodySize = 30_000_000);
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));
builder.Services.AddMemoryCache();
builder.Services.AddResponseCompression(o =>
{
    o.EnableForHttps = true;
    o.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(new[] { "application/wasm", "application/octet-stream" });
});
var app = builder.Build();

var adminPassword = app.Configuration["Admin:Password"] ?? "";
var cs = BuildConnectionString(app.Configuration["DATABASE_URL"] ?? "");
if (cs == "") throw new InvalidOperationException("DATABASE_URL is not set");
var tokens = new ConcurrentDictionary<string, DateTime>();
var lastPlay = new ConcurrentDictionary<string, DateTime>();

static string BuildConnectionString(string url)
{
    if (!url.StartsWith("postgres", StringComparison.OrdinalIgnoreCase)) return url;
    var u = new Uri(url);
    var ui = u.UserInfo.Split(':', 2);
    return new NpgsqlConnectionStringBuilder
    {
        Host = u.Host,
        Port = u.Port > 0 ? u.Port : 5432,
        Database = u.AbsolutePath.Trim('/'),
        Username = Uri.UnescapeDataString(ui[0]),
        Password = Uri.UnescapeDataString(ui.Length > 1 ? ui[1] : ""),
        SslMode = SslMode.Require
    }.ConnectionString;
}

async Task<NpgsqlConnection> Db() { var c = new NpgsqlConnection(cs); await c.OpenAsync(); return c; }

NpgsqlCommand Cmd(NpgsqlConnection c, string sql, params object?[] args)
{
    var cmd = new NpgsqlCommand(sql, c);
    foreach (var a in args) cmd.Parameters.Add(new NpgsqlParameter { Value = a ?? DBNull.Value });
    return cmd;
}

bool Authed(HttpRequest r) =>
    r.Headers.TryGetValue("X-Admin-Token", out var t) && tokens.TryGetValue(t.ToString(), out var exp) && exp > DateTime.UtcNow;

async Task<object> StatsJson(NpgsqlCommand cmd)
{
    await using var r = await cmd.ExecuteReaderAsync();
    await r.ReadAsync();
    return new { plays = r.GetInt32(0), downloads = r.GetInt32(1) };
}

async Task<IResult> SaveUpload(HttpRequest req, string ext, string ctype, Func<byte[], bool> valid)
{
    if (!Authed(req)) return Results.Unauthorized();
    using var ms = new MemoryStream();
    await req.Body.CopyToAsync(ms);
    var b = ms.ToArray();
    if (!valid(b)) return Results.BadRequest("Wrong file type or too large");
    var name = Guid.NewGuid().ToString("N") + ext;
    await using var c = await Db();
    await using var cmd = Cmd(c, "INSERT INTO uploads (name, ctype, data) VALUES ($1, $2, $3)", name, ctype, b);
    await cmd.ExecuteNonQueryAsync();
    return Results.Json(new { url = $"{req.Scheme}://{req.Host}/uploads/{name}" });
}

await using (var c = await Db())
{
    foreach (var sql in new[]
    {
        "CREATE TABLE IF NOT EXISTS kv (k text PRIMARY KEY, v text NOT NULL)",
        "CREATE TABLE IF NOT EXISTS stats (id int PRIMARY KEY, plays int NOT NULL, downloads int NOT NULL)",
        "INSERT INTO stats (id, plays, downloads) VALUES (1, 0, 0) ON CONFLICT (id) DO NOTHING",
        "CREATE TABLE IF NOT EXISTS uploads (name text PRIMARY KEY, ctype text NOT NULL, data bytea NOT NULL)"
    })
    {
        await using var init = Cmd(c, sql);
        await init.ExecuteNonQueryAsync();
    }
}

app.UseResponseCompression();
app.UseCors();
app.UseDefaultFiles();
var staticOptions = new StaticFileOptions
{
    ServeUnknownFileTypes = true,
    OnPrepareResponse = ctx =>
    {
        // files with a fingerprint in their name never change; everything else is re-checked every time
        var fingerprinted = Regex.IsMatch(ctx.File.Name, @"\.(?=[a-z0-9]*\d)[a-z0-9]{10}\.[a-z0-9]+$");
        ctx.Context.Response.Headers.CacheControl = fingerprinted ? "public, max-age=31536000, immutable" : "no-cache";
    }
};
app.UseStaticFiles(staticOptions);

app.MapGet("/api/store", async Task<IResult> () =>
{
    await using var c = await Db();
    await using var cmd = Cmd(c, "SELECT v FROM kv WHERE k = 'store'");
    var v = await cmd.ExecuteScalarAsync() as string;
    return v is null ? Results.NoContent() : Results.Content(v, "application/json");
});

app.MapPut("/api/store", async Task<IResult> (HttpRequest req) =>
{
    if (!Authed(req)) return Results.Unauthorized();
    using var reader = new StreamReader(req.Body);
    var json = await reader.ReadToEndAsync();
    if (json.Length > 3_000_000) return Results.BadRequest();
    try { using var d = JsonDocument.Parse(json); } catch { return Results.BadRequest(); }
    await using var c = await Db();
    await using var cmd = Cmd(c, "INSERT INTO kv (k, v) VALUES ('store', $1) ON CONFLICT (k) DO UPDATE SET v = EXCLUDED.v", json);
    await cmd.ExecuteNonQueryAsync();
    return Results.Ok();
});

app.MapPost("/api/login", async Task<IResult> (HttpRequest req) =>
{
    var given = "";
    try
    {
        using var doc = await JsonDocument.ParseAsync(req.Body);
        given = doc.RootElement.GetProperty("password").GetString() ?? "";
    }
    catch { }
    var ok = adminPassword.Length >= 6 && CryptographicOperations.FixedTimeEquals(
        SHA256.HashData(Encoding.UTF8.GetBytes(given)), SHA256.HashData(Encoding.UTF8.GetBytes(adminPassword)));
    if (!ok) { await Task.Delay(800); return Results.Unauthorized(); }
    var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    tokens[token] = DateTime.UtcNow.AddHours(12);
    foreach (var k in tokens.Where(x => x.Value < DateTime.UtcNow).Select(x => x.Key).ToList()) tokens.TryRemove(k, out _);
    return Results.Json(new { token });
});

app.MapPost("/api/upload", (HttpRequest req) => SaveUpload(req, ".jpg", "image/jpeg",
    b => b.Length > 3 && b.Length < 4_000_000 && b[0] == 0xFF && b[1] == 0xD8));

app.MapPost("/api/upload-audio", (HttpRequest req) => SaveUpload(req, ".mp3", "audio/mpeg",
    b => b.Length > 4 && b.Length < 28_000_000 && ((b[0] == 'I' && b[1] == 'D' && b[2] == '3') || (b[0] == 0xFF && (b[1] & 0xE0) == 0xE0))));

app.MapGet("/uploads/{name}", async Task<IResult> (string name, HttpContext ctx, IMemoryCache cache) =>
{
    if (!Regex.IsMatch(name, @"^[a-f0-9]{32}\.(jpg|mp3)$")) return Results.NotFound();
    if (!cache.TryGetValue(name, out (string Type, byte[] Data) item))
    {
        await using var c = await Db();
        await using var cmd = Cmd(c, "SELECT ctype, data FROM uploads WHERE name = $1", name);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return Results.NotFound();
        item = (r.GetString(0), (byte[])r[1]);
        if (item.Data.Length < 8_000_000)
            cache.Set(name, item, new MemoryCacheEntryOptions { SlidingExpiration = TimeSpan.FromMinutes(30) });
    }
    ctx.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
    return Results.File(item.Data, item.Type, enableRangeProcessing: true);
});

app.MapGet("/api/stats", async Task<IResult> () =>
{
    await using var c = await Db();
    await using var cmd = Cmd(c, "SELECT plays, downloads FROM stats WHERE id = 1");
    return Results.Json(await StatsJson(cmd));
});

app.MapPost("/api/stats/play", async Task<IResult> (HttpContext ctx) =>
{
    var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var now = DateTime.UtcNow;
    var counted = !lastPlay.TryGetValue(ip, out var last) || now - last > TimeSpan.FromMinutes(30);
    if (counted)
    {
        lastPlay[ip] = now;
        if (lastPlay.Count > 5000)
            foreach (var k in lastPlay.Where(x => now - x.Value > TimeSpan.FromHours(1)).Select(x => x.Key).ToList()) lastPlay.TryRemove(k, out _);
    }
    await using var c = await Db();
    await using var cmd = Cmd(c, counted
        ? "UPDATE stats SET plays = plays + 1 WHERE id = 1 RETURNING plays, downloads"
        : "SELECT plays, downloads FROM stats WHERE id = 1");
    return Results.Json(await StatsJson(cmd));
});

app.MapPut("/api/stats/downloads", async Task<IResult> (HttpRequest req) =>
{
    if (!Authed(req)) return Results.Unauthorized();
    int value;
    try
    {
        using var doc = await JsonDocument.ParseAsync(req.Body);
        value = doc.RootElement.GetProperty("value").GetInt32();
    }
    catch { return Results.BadRequest(); }
    if (value < 0 || value > 10_000_000) return Results.BadRequest();
    await using var c = await Db();
    await using var cmd = Cmd(c, "UPDATE stats SET downloads = $1 WHERE id = 1 RETURNING plays, downloads", value);
    return Results.Json(await StatsJson(cmd));
});

var lastDl = new ConcurrentDictionary<string, DateTime>();

app.MapGet("/api/download", async Task<IResult> (HttpContext ctx, IMemoryCache cache) =>
{
    await using var c = await Db();
    string? json;
    await using (var q = Cmd(c, "SELECT v FROM kv WHERE k = 'store'")) json = await q.ExecuteScalarAsync() as string;
    if (json is null) return Results.NotFound();

    string? url = null, title = null, free = null;
    try
    {
        using var d = JsonDocument.Parse(json);
        if (d.RootElement.TryGetProperty("Banners", out var b))
        {
            if (b.TryGetProperty("set.song.audio", out var a)) url = a.GetString();
            if (b.TryGetProperty("set.song.title", out var t)) title = t.GetString();
            if (b.TryGetProperty("set.song.free", out var f)) free = f.GetString();
        }
    }
    catch { }
    if (string.IsNullOrEmpty(url) || free == "0") return Results.NotFound();
    var name = url[(url.LastIndexOf('/') + 1)..];
    if (!Regex.IsMatch(name, @"^[a-f0-9]{32}\.mp3$")) return Results.NotFound();

    if (!cache.TryGetValue(name, out (string Type, byte[] Data) item))
    {
        await using var cmd = Cmd(c, "SELECT ctype, data FROM uploads WHERE name = $1", name);
        await using var r = await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return Results.NotFound();
        item = (r.GetString(0), (byte[])r[1]);
        if (item.Data.Length < 8_000_000)
            cache.Set(name, item, new MemoryCacheEntryOptions { SlidingExpiration = TimeSpan.FromMinutes(30) });
    }

    var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    var now = DateTime.UtcNow;
    var range = ctx.Request.Headers["Range"].ToString();
    if ((range == "" || range.StartsWith("bytes=0-")) && (!lastDl.TryGetValue(ip, out var last) || now - last > TimeSpan.FromHours(1)))
    {
        lastDl[ip] = now;
        await using var up = Cmd(c, "UPDATE stats SET downloads = downloads + 1 WHERE id = 1");
        await up.ExecuteNonQueryAsync();
    }

    var safe = Regex.Replace(title ?? "Yiki Yiki", @"[^\w\- ]", "").Trim();
    if (safe == "") safe = "Yiki Yiki";
    return Results.File(item.Data, item.Type, $"{safe} - Yiki Yiki Gang.mp3", enableRangeProcessing: true);
});
app.MapFallbackToFile("index.html", staticOptions);
app.Run();