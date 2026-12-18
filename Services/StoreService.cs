using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.JSInterop;
using YikiYikiGang.Models;

namespace YikiYikiGang.Services;

public record StoreData(List<string> Categories, List<Product> Products, Dictionary<string, string> Banners);

public class StoreService(IJSRuntime js, HttpClient http)
{
    private const string TokenKey = "yyg-token";
    public event Action? Changed;
    public string? Error { get; private set; }
    public string? Token { get; private set; }
    public bool IsAdmin => Token is not null;

    public async Task InitAsync()
    {
        try { Token = await js.InvokeAsync<string?>("sessionStorage.getItem", TokenKey); } catch { }
        try
        {
            var json = await http.GetStringAsync("api/store");
            if (!string.IsNullOrWhiteSpace(json))
            {
                var d = JsonSerializer.Deserialize<StoreData>(json);
                if (d is not null) { Catalog.Categories = d.Categories; Catalog.All = d.Products; Catalog.Banners = d.Banners; }
            }
        }
        catch { }
        Changed?.Invoke();
    }

    public async Task<bool> LoginAsync(string password)
    {
        try
        {
            var res = await http.PostAsync("api/login",
                new StringContent(JsonSerializer.Serialize(new { password }), Encoding.UTF8, "application/json"));
            if (!res.IsSuccessStatusCode) return false;
            using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync());
            Token = doc.RootElement.GetProperty("token").GetString();
            try { await js.InvokeVoidAsync("sessionStorage.setItem", TokenKey, Token); } catch { }
            Error = null;
            Changed?.Invoke();
            return true;
        }
        catch { Error = "Could not reach the server. Is it running?"; Changed?.Invoke(); return false; }
    }

    public async Task LogoutAsync()
    {
        Token = null;
        try { await js.InvokeVoidAsync("sessionStorage.removeItem", TokenKey); } catch { }
        Changed?.Invoke();
    }

    public async Task SaveAsync()
    {
        if (Token is null) { Error = "Please log in to save."; Changed?.Invoke(); return; }
        try
        {
            var json = JsonSerializer.Serialize(new StoreData(Catalog.Categories, Catalog.All, Catalog.Banners));
            using var req = new HttpRequestMessage(HttpMethod.Put, "api/store") { Content = new StringContent(json, Encoding.UTF8, "application/json") };
            req.Headers.Add("X-Admin-Token", Token);
            var res = await http.SendAsync(req);
            if (res.StatusCode == HttpStatusCode.Unauthorized) { await LogoutAsync(); Error = "Your session ended. Please log in again."; }
            else if (!res.IsSuccessStatusCode) Error = "The server could not save your changes.";
            else Error = null;
        }
        catch { Error = "Could not reach the server. Your change was not saved."; }
        Changed?.Invoke();
    }

    public async Task ResetAsync()
    {
        Catalog.Reset();
        await SaveAsync();
    }

    public async Task<string> UploadAudioAsync(Stream stream)
    {
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        using var req = new HttpRequestMessage(HttpMethod.Post, "api/upload-audio") { Content = new ByteArrayContent(ms.ToArray()) };
        req.Content.Headers.ContentType = new MediaTypeHeaderValue("audio/mpeg");
        req.Headers.Add("X-Admin-Token", Token ?? "");
        var res = await http.SendAsync(req);
        res.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync());
        return doc.RootElement.GetProperty("url").GetString()!;
    }

    public async Task<string> UploadAsync(byte[] bytes)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "api/upload") { Content = new ByteArrayContent(bytes) };
        req.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        req.Headers.Add("X-Admin-Token", Token ?? "");
        var res = await http.SendAsync(req);
        res.EnsureSuccessStatusCode();
        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync());
        return doc.RootElement.GetProperty("url").GetString()!;
    }
}