using System.Net.Http.Json;

namespace YikiYikiGang.Services;

public record SiteStats(int Plays, int Downloads);

public class StatsService(HttpClient http, StoreService store)
{
    public SiteStats Current { get; private set; } = new(0, 0);

    public async Task LoadAsync()
    {
        try { var s = await http.GetFromJsonAsync<SiteStats>("api/stats"); if (s is not null) Current = s; } catch { }
    }

    public async Task PlayAsync()
    {
        try
        {
            var res = await http.PostAsync("api/stats/play", null);
            if (res.IsSuccessStatusCode) { var s = await res.Content.ReadFromJsonAsync<SiteStats>(); if (s is not null) Current = s; }
        }
        catch { }
    }

    public async Task<bool> SetDownloadsAsync(int value)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Put, "api/stats/downloads") { Content = JsonContent.Create(new { value }) };
            req.Headers.Add("X-Admin-Token", store.Token ?? "");
            var res = await http.SendAsync(req);
            if (!res.IsSuccessStatusCode) return false;
            var s = await res.Content.ReadFromJsonAsync<SiteStats>();
            if (s is not null) Current = s;
            return true;
        }
        catch { return false; }
    }
}