using System.Globalization;
using System.Text.RegularExpressions;

namespace Interactive8.Overlay;

/// <summary>What the overlay pages need to draw a window. All values are CSS strings.</summary>
public sealed record Theme(string Bg, string BgTop, string Border, string Text, string Sub, string Tag);

public sealed record Preset(string Key, string Label, string ChatNames, Theme Theme);

/// <summary>
/// Window colors for the overlays: the menu colors of the numbered Final Fantasy games, plus a custom color.
/// A stored color is a preset key ("7", "9-blue", "10-2"...) or a custom "#rrggbb" (see Settings.WindowOpacity).
/// </summary>
public static class ColorPresets
{
    private const string LightBorder = "rgba(225,230,255,.85)";
    private const string White = "#ffffff";

    public static readonly IReadOnlyList<Preset> All = Build();

    private static List<Preset> Build()
    {
        var list = new List<Preset>();
        void Add(string key, string label, string names, Theme t) => list.Add(new Preset(key, label, names, t));

        Add("1", "FF I-III (NES)", "1-3", Flat("#000000", 1, "#ffffff"));
        Add("4", "FF IV (SNES)", "4", Flat("#000094", 1, LightBorder));
        Add("5", "FF V-VI (SNES)", "5-6", Vertical(new[] { "#0042AD", "#002173", "#000829" }, 1, LightBorder));
        Add("7", "FF VII", "7", Corners("#0000B0", "#000080", "#000050", "#000020", 1, LightBorder));
        Add("8", "FF VIII", "8", new Theme("#636363", "none", "#212121", White, "#424242", "#424242"));
        Add("9", "FF IX (gray)", "9", Vertical(new[] { "#737373", "#424242" }, 1, LightBorder));
        Add("9-blue", "FF IX (classic blue)", "9-blue", Vertical(new[] { "#294A9C", "#102152" }, 1, LightBorder));
        Add("10", "FF X", "10 or x", Flat("#104473", .75, "#40B9E1"));
        Add("10-2", "FF X-2", "10-2 or x-2", Flat("#2680B2", .85, "rgba(190,230,255,.9)"));
        Add("11", "FF XI", "11 or xi", Flat("#182438", .85, "rgba(160,175,205,.8)"));
        Add("12", "FF XII", "12 or xii", Flat("#1C1814", .88, "#B89C60"));
        Add("13", "FF XIII", "13 or xiii", Flat("#0F141C", .85, "#6ED2FF"));
        Add("14", "FF XIV (dark)", "14 or xiv", Flat("#222222", .9, "rgba(200,200,200,.7)"));
        Add("14-blue", "FF XIV (classic blue)", "14-blue", Flat("#162E62", .9, "rgba(170,190,235,.85)"));
        Add("15", "FF XV", "15 or xv", Flat("#0A0A0C", .85, "rgba(220,220,225,.6)"));
        Add("16", "FF XVI", "16 or xvi", Flat("#121110", .9, "#9C8658"));
        return list;
    }

    // ---- theme builders ----

    private static string Rgba(string hex, double alpha)
    {
        var (r, g, b) = Parse(hex);
        return $"rgba({r},{g},{b},{alpha.ToString("0.##", CultureInfo.InvariantCulture)})";
    }

    private static Theme Flat(string hex, double alpha, string border) =>
        new(Rgba(hex, alpha), "none", border.StartsWith('#') ? Rgba(border, 1) : border, White, "rgba(0,0,0,.3)", "rgba(0,0,0,.35)");

    private static Theme Vertical(string[] stops, double alpha, string border) =>
        new($"linear-gradient(to bottom, {string.Join(", ", stops.Select(s => Rgba(s, alpha)))})", "none", border, White,
            "rgba(0,0,0,.3)", "rgba(0,0,0,.35)");

    /// <summary>Four-corner gradient: the bottom pair is the base layer; the top pair is drawn over it, fading out downward.</summary>
    private static Theme Corners(string tl, string tr, string bl, string br, double alpha, string border) =>
        new($"linear-gradient(to right, {Rgba(bl, alpha)}, {Rgba(br, alpha)})",
            $"linear-gradient(to right, {Rgba(tl, alpha)}, {Rgba(tr, alpha)})", border, White, "rgba(0,0,40,.4)", "rgba(0,0,40,.5)");

    private static (int, int, int) Parse(string hex)
    {
        var h = hex.TrimStart('#');
        return (int.Parse(h[..2], NumberStyles.HexNumber), int.Parse(h[2..4], NumberStyles.HexNumber),
                int.Parse(h[4..6], NumberStyles.HexNumber));
    }

    // ---- parsing / describing ----

    private static readonly Regex HexRe = new("^#?([0-9a-fA-F]{6})$", RegexOptions.Compiled);
    private static readonly Regex GameRe = new("^(?:ff)?([0-9]{1,2}|[ivx]{1,5})(?:-?(2|blue|b))?$", RegexOptions.Compiled);
    private static readonly Dictionary<string, int> Roman = new()
    {
        ["i"] = 1, ["ii"] = 2, ["iii"] = 3, ["iv"] = 4, ["v"] = 5, ["vi"] = 6, ["vii"] = 7, ["viii"] = 8, ["ix"] = 9,
        ["x"] = 10, ["xi"] = 11, ["xii"] = 12, ["xiii"] = 13, ["xiv"] = 14, ["xv"] = 15, ["xvi"] = 16,
    };

    /// <summary>Turns chat/UI input ("7", "x", "ffviii", "9-blue", "#ff8800") into a stored value, or null.</summary>
    public static string? Normalize(string input)
    {
        var s = input.Trim().ToLowerInvariant().Replace(" ", "").Replace("_", "-");
        if (s.Length == 0) return null;
        var hex = HexRe.Match(s);
        if (hex.Success) return "#" + hex.Groups[1].Value;

        var m = GameRe.Match(s);
        if (!m.Success) return null;
        var token = m.Groups[1].Value;
        int number;
        if (char.IsDigit(token[0])) number = int.Parse(token);
        else if (!Roman.TryGetValue(token, out number)) return null;

        var suffix = m.Groups[2].Value;
        number = number switch { 2 or 3 => 1, 6 => 5, _ => number };
        var key = suffix switch { "2" => $"{number}-2", "blue" or "b" => $"{number}-blue", _ => number.ToString() };
        return All.Any(p => p.Key == key) ? key : null;
    }

    public static Preset? Find(string value) => All.FirstOrDefault(p => p.Key == value);

    public static string Describe(string value) =>
        Find(value) is { } p ? p.Label : $"custom {value}";

    public static string Usage =>
        "!color 1-16 for a game's menu color (x = 10, 9-blue, 14-blue also work), or a hex like #ff8800.";

    /// <summary>The theme for the current settings. Custom colors are a flat color at the chosen opacity.</summary>
    public static Theme ThemeFor(Settings settings)
    {
        var value = Normalize(settings.WindowColor) ?? "7";
        if (Find(value) is { } preset) return preset.Theme;
        var alpha = Math.Clamp(settings.WindowOpacity, 0, 100) / 100.0;
        return Flat(value, alpha, LightBorder);
    }
}