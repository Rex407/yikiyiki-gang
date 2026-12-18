namespace YikiYikiGang.Models;

// Put your real links between the quotes. Empty ones are hidden.
public static class Social
{
    public const string Facebook = "";
    public const string Instagram = "";
    public const string TikTok = "";

    public static string Announcement =>
        Catalog.Banners.TryGetValue("set.announce", out var t) ? t : "NEW DROP COMING SOON  |  PAY WITH AIRTEL MONEY OR TNM MPAMBA";

    public static IEnumerable<(string Name, string Url)> Links
    {
        get
        {
            if (Facebook != "") yield return ("FACEBOOK", Facebook);
            if (Instagram != "") yield return ("INSTAGRAM", Instagram);
            if (TikTok != "") yield return ("TIKTOK", TikTok);
            yield return ("WHATSAPP", "https://wa.me/" + ShopInfo.WhatsApp);
        }
    }
}