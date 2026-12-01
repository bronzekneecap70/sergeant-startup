using System.Text.Json;
using System.Windows.Media.Imaging;
using SergeantStartup.Core;

namespace SergeantStartup.App.Services;

/// <summary>
/// Sgt. Bootstrap's pixel art (made at build time by assets/make_art.py) and his holiday costume.
/// The costume comes from the PC clock only; "--holiday=name" shows one for previews and screenshots.
/// </summary>
public static class Art
{
    public sealed record Info(int SpriteHeight, int Width, int Height, int HeadCenterX, int HatTopY, int FeetY);

    public static Info Size { get; } = ReadInfo();

    /// <summary>A holiday from the --holiday= argument (preview), or null.</summary>
    public static Holiday? Preview { get; set; }

    /// <summary>The costume to wear now.</summary>
    public static Holiday Holiday =>
        Preview ?? (Settings.Current.HolidayCostumes ? Holidays.Active(DateOnly.FromDateTime(DateTime.Now)) : Holiday.None);

    public static BitmapImage FullBody => Load("full", Holiday);

    public static BitmapImage Bust => Load("bust", Holiday);

    private static readonly Dictionary<string, BitmapImage> Cache = new();

    private static BitmapImage Load(string kind, Holiday holiday)
    {
        var name = holiday == Holiday.None ? kind : $"{kind}-{Holidays.Slug(holiday)}";
        if (Cache.TryGetValue(name, out var cached)) return cached;
        var image = new BitmapImage();
        image.BeginInit();
        image.UriSource = new Uri($"pack://application:,,,/Assets/Art/{name}.png");
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        image.Freeze();
        Cache[name] = image;
        return image;
    }

    private static Info ReadInfo()
    {
        using var doc = JsonDocument.Parse(AppData.ReadBuiltIn("art.json"));
        var r = doc.RootElement;
        return new Info(r.GetProperty("spriteHeight").GetInt32(), r.GetProperty("width").GetInt32(), r.GetProperty("height").GetInt32(),
            r.GetProperty("headCenterX").GetInt32(), r.GetProperty("hatTopY").GetInt32(), r.GetProperty("feetY").GetInt32());
    }
}
