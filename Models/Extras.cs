using System.Text.Json;

namespace YikiYikiGang.Models;

public record Review(string Name, string Text);
public record Faq(string Q, string A);

public static class Extras
{
    private static T Load<T>(string key, T def)
    {
        try { if (Catalog.Banners.TryGetValue(key, out var j) && !string.IsNullOrWhiteSpace(j)) return JsonSerializer.Deserialize<T>(j) ?? def; }
        catch { }
        return def;
    }
    private static string S(string key, string def) => Catalog.Banners.TryGetValue(key, out var v) ? v : def;

    public static List<Review> Reviews => Load("set.reviews", new List<Review>());
    public static void SetReviews(List<Review> l) => Catalog.Banners["set.reviews"] = JsonSerializer.Serialize(l);

    public static List<Faq> Faqs => Load("set.faqs", DefaultFaqs());
    public static void SetFaqs(List<Faq> l) => Catalog.Banners["set.faqs"] = JsonSerializer.Serialize(l);

    public static bool CountdownOn => S("set.cd.on", "1") == "1";
    public static string CountdownTitle => S("set.cd.title", "THE NEXT DROP");
    public static DateTime DropDate => DateTime.TryParse(S("set.cd.date", ""), out var d) ? d : new DateTime(2027, 1, 31, 18, 0, 0);
    public static string VideoUrl => S("set.video", "");

    // Edit these default answers to match how your business really works
    private static List<Faq> DefaultFaqs() => new()
    {
        new("How do I pay?", "Place your order, then send the total with Airtel Money or TNM Mpamba to the number shown. Use your order reference, then send us the order on WhatsApp."),
        new("How long does delivery take?", "Message us on WhatsApp with your location and we will confirm the delivery time and cost."),
        new("What size should I order?", "Open the size guide on this page, or message us on WhatsApp and we will help you choose."),
        new("Can I exchange an item?", "Message us on WhatsApp as soon as you receive your order and we will help."),
    };
}