using System.Text.Json;
using Microsoft.JSInterop;
using YikiYikiGang.Models;

namespace YikiYikiGang.Services;

public class CartService(IJSRuntime js)
{
    private const string Key = "yyg-cart";

    public Dictionary<int, int> Lines { get; private set; } = new();
    public Order? LastOrder { get; set; }
    public event Action? Changed;

    public int Count => Lines.Values.Sum();
    public decimal Total => Lines.Sum(l => (Catalog.Find(l.Key)?.Price ?? 0) * l.Value);

    public async Task InitAsync()
    {
        try
        {
            var json = await js.InvokeAsync<string?>("localStorage.getItem", Key);
            if (!string.IsNullOrEmpty(json))
                Lines = JsonSerializer.Deserialize<Dictionary<int, int>>(json) ?? new();
        }
        catch { Lines = new(); }
        Changed?.Invoke();
    }

    public Task AddAsync(int id) => ChangeAsync(id, 1);
    public Task IncAsync(int id) => ChangeAsync(id, 1);
    public Task DecAsync(int id) => ChangeAsync(id, -1);
    public Task RemoveAsync(int id) { Lines.Remove(id); return SaveAsync(); }
    public Task ClearAsync() { Lines.Clear(); return SaveAsync(); }

    private Task ChangeAsync(int id, int delta)
    {
        var q = Lines.GetValueOrDefault(id) + delta;
        if (q < 1) Lines.Remove(id); else Lines[id] = q;
        return SaveAsync();
    }

    private async Task SaveAsync()
    {
        try { await js.InvokeVoidAsync("localStorage.setItem", Key, JsonSerializer.Serialize(Lines)); }
        catch { }
        Changed?.Invoke();
    }
}