namespace Flowline.Core.Themes;

/// <summary>ARGB palette. Colors are 0xAARRGGBB.</summary>
public sealed record Palette(string Id, string Name, bool Dark,
    uint Bg, uint Surface, uint Border, uint Text, uint Muted, uint Accent, uint Accent2, LiveMotion SuggestedMotion);

public static class Palettes
{
    // Warm Linen — Day (Cool Mist) & Night (Warm Ember): Rakesh's house theme.
    public static readonly Palette WarmLinenDay = new("warm-linen", "Warm Linen · Day", false,
        0xFFF2F5F7, 0xFFF8FAFC, 0xFFD8E2EA, 0xFF3D5061, 0xFF7A96AA, 0xFF5B8FA8, 0xFF7BAEC4, LiveMotion.Orbs);
    public static readonly Palette WarmLinenNight = new("warm-linen", "Warm Linen · Night", true,
        0xFF0F0C09, 0xFF191410, 0xFF2E2419, 0xFFEDE4D5, 0xFF8C7B65, 0xFFC49A6C, 0xFFE0B07A, LiveMotion.Stars);

    public static readonly IReadOnlyList<Palette> All = new[]
    {
        WarmLinenDay,
        new Palette("oled", "OLED Black", true, 0xFF000000, 0xFF0A0A0A, 0xFF1C1C1C, 0xFFF2F2F2, 0xFF8A8A8A, 0xFF9AB8FF, 0xFFC4D4FF, LiveMotion.Stars),
        new Palette("glass", "Frosted Glass", true, 0xFF101826, 0xCC1A2436, 0x553B4A63, 0xFFEAF1FB, 0xFF93A4BC, 0xFF7FC8F8, 0xFFB2E1FF, LiveMotion.Aurora),
        new Palette("forest", "Forest Calm", true, 0xFF0D1712, 0xFF14211A, 0xFF22362B, 0xFFE3EFE6, 0xFF86A391, 0xFF7FBF8E, 0xFFA8D8B2, LiveMotion.Particles),
        new Palette("festive", "Indian Festive", true, 0xFF1A0A0A, 0xFF261010, 0xFF3D1A14, 0xFFFFEBD2, 0xFFC79A7A, 0xFFFF9933, 0xFFFFC857, LiveMotion.Particles),
        new Palette("ocean", "Ocean Wave", false, 0xFFEFF6F8, 0xFFF7FBFC, 0xFFD2E4EA, 0xFF2D4A57, 0xFF6F8F9C, 0xFF2F8FA8, 0xFF62B6CB, LiveMotion.Waves),
        new Palette("mono", "Paper Mono", false, 0xFFF4F4F2, 0xFFFAFAF8, 0xFFDDDDD8, 0xFF2B2B2B, 0xFF808080, 0xFF2B2B2B, 0xFF555555, LiveMotion.None),
        new Palette("monsoon", "Monsoon", true, 0xFF0E141A, 0xFF151E26, 0xFF24313D, 0xFFDDE7EF, 0xFF7E93A6, 0xFF6FA8DC, 0xFF9CC6EA, LiveMotion.Rain),
    };

    public static Palette Resolve(ThemeSettings t, bool systemNight)
    {
        bool night = t.ForceNight || (t.FollowSystemNight && systemNight);
        var basePal = t.PaletteId == "warm-linen"
            ? (night ? WarmLinenNight : WarmLinenDay)
            : All.FirstOrDefault(p => p.Id == t.PaletteId) ?? WarmLinenDay;
        return basePal with
        {
            Accent = TryParse(t.CustomAccent) ?? basePal.Accent,
            Bg = TryParse(t.CustomBackground) ?? basePal.Bg,
            Text = TryParse(t.CustomText) ?? basePal.Text,
        };
    }

    /// <summary>Parses "#RRGGBB" or "#AARRGGBB".</summary>
    public static uint? TryParse(string? hex)
    {
        if (string.IsNullOrWhiteSpace(hex)) return null;
        var h = hex.Trim().TrimStart('#');
        if (h.Length == 6) h = "FF" + h;
        return h.Length == 8 && uint.TryParse(h, System.Globalization.NumberStyles.HexNumber, null, out var v) ? v : null;
    }

    /// <summary>WCAG relative-luminance contrast ratio, used to warn on unreadable custom colors.</summary>
    public static double Contrast(uint a, uint b)
    {
        static double L(uint c)
        {
            double Ch(uint v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * Ch((c >> 16) & 0xFF) + 0.7152 * Ch((c >> 8) & 0xFF) + 0.0722 * Ch(c & 0xFF);
        }
        double la = L(a), lb = L(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }
}
