namespace YikiYikiGang.Models;

public static class PhotoStyle
{
    private static string DefaultFit(string key) => key == "hero" ? "cover" : "contain";
    public static string Fit(string key) => Catalog.Banners.GetValueOrDefault(key + ".fit", DefaultFit(key));
    public static string Css(string key) => $"pos-{Catalog.Banners.GetValueOrDefault(key + ".pos", "center")} fit-{Fit(key)}";
    public static bool Contain(string key) => Fit(key) == "contain";
}