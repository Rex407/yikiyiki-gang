using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using YikiYikiGang;
using YikiYikiGang.Models;
using YikiYikiGang.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");
var apiBase = builder.HostEnvironment.IsDevelopment() ? Api.Base : builder.HostEnvironment.BaseAddress;
builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(apiBase) });
builder.Services.AddScoped<CartService>();
builder.Services.AddScoped<StoreService>();
builder.Services.AddScoped<StatsService>();
await builder.Build().RunAsync();