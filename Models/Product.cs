namespace YikiYikiGang.Models;

public record Product(int Id, string Name, string Category, decimal Price, string Emoji, string? Tag = null, string? Image = null);
public record OrderLine(string Name, int Qty, decimal Price);
public record Order(string Ref, string Name, string Phone, string Address, string Method, decimal Total, List<OrderLine> Lines);

public static class Money
{
    public static string Mk(this decimal v) => "MK " + v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
}

// Change these to your real numbers
public static class ShopInfo
{
    public const string Airtel = "0999 000 000";
    public const string Mpamba = "0888 000 000";
    public const string WhatsApp = "265999000000";
    public const string Email = "hello@yikiyikigang.com";
}

public static class Catalog
{
    public static List<string> Categories = DefaultCategories();
    public static List<Product> All = DefaultProducts();
    public static Dictionary<string, string> Banners = new();

    public static Product? Find(int id) => All.FirstOrDefault(p => p.Id == id);

    public static void Reset() { Categories = DefaultCategories(); All = DefaultProducts(); Banners = new(); }

    private static List<string> DefaultCategories() => new() { "T-shirts", "Hoodies", "Caps", "Capes", "Accessories" };

    private static List<Product> DefaultProducts() => new()
    {
        new(1, "Gang Tee - Black", "T-shirts", 25000, "\U0001F455", "BESTSELLER"),
        new(2, "Crown Tee - White", "T-shirts", 25000, "\U0001F455"),
        new(3, "Lion Tee - Gold Print", "T-shirts", 30000, "\U0001F455", "NEW"),
        new(4, "Gang Hoodie - Black", "Hoodies", 65000, "\U0001F9E5", "BESTSELLER"),
        new(5, "Gold Crest Hoodie", "Hoodies", 70000, "\U0001F9E5"),
        new(6, "Crown Cap - Black", "Caps", 18000, "\U0001F9E2"),
        new(7, "Lion Cap - White", "Caps", 18000, "\U0001F9E2", "NEW"),
        new(8, "Royal Cape - Black and Gold", "Capes", 85000, "\U0001F9B8", "LIMITED"),
        new(9, "Heritage Cape", "Capes", 95000, "\U0001F9B8"),
        new(10, "Gold Chain Pendant", "Accessories", 35000, "\U0001F451"),
        new(11, "Gang Beanie", "Accessories", 15000, "\U0001F9F6"),
        new(12, "Crown Keychain", "Accessories", 8000, "\U0001F511"),
    };
}