using Microsoft.AspNetCore.Components;
using YikiYikiGang.Services;

namespace YikiYikiGang.Components;

public abstract class CartPageBase : ComponentBase, IDisposable
{
    [Inject] protected CartService Cart { get; set; } = default!;
    [Inject] protected StoreService Store { get; set; } = default!;
    protected override void OnInitialized() { Cart.Changed += Refresh; Store.Changed += Refresh; }
    private void Refresh() => InvokeAsync(StateHasChanged);
    public void Dispose() { Cart.Changed -= Refresh; Store.Changed -= Refresh; }
}