namespace YikiYikiGang.Models;

public static class Song
{
    public const int SongId = 9001;
    private static string S(string k, string d) => Catalog.Banners.TryGetValue(k, out var v) ? v : d;
    public static string Title => S("set.song.title", "Yiki Yiki");
    public static string Desc => S("set.song.desc", "The official theme song of Yiki Yiki Gang. Loyalty. Respect. Hustle. Family.");
    public static decimal Price => decimal.TryParse(S("set.song.price", "0"), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var p) ? p : 0;
    public static string Audio => S("set.song.audio", "");
    public static string Cover => S("set.song.cover", "");
    public static bool Has => Audio != "";
    public static bool ForSale => Has && Price > 0 && Catalog.Find(SongId) is not null;
}