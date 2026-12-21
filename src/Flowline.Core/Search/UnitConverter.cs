using System.Globalization;
using System.Text.RegularExpressions;

namespace Flowline.Core.Search;

/// <summary>"5 km to mi", "100 f in c", "2 gb to mb" — offline unit conversion (Kvaesitso-style).</summary>
public static partial class UnitConverter
{
    private static readonly Dictionary<string, (string Dim, double Factor)> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mm"] = ("len", 0.001), ["cm"] = ("len", 0.01), ["m"] = ("len", 1), ["km"] = ("len", 1000),
        ["in"] = ("len", 0.0254), ["ft"] = ("len", 0.3048), ["yd"] = ("len", 0.9144), ["mi"] = ("len", 1609.344),
        ["mg"] = ("mass", 0.000001), ["g"] = ("mass", 0.001), ["kg"] = ("mass", 1), ["t"] = ("mass", 1000),
        ["oz"] = ("mass", 0.0283495), ["lb"] = ("mass", 0.453592),
        ["ml"] = ("vol", 0.001), ["l"] = ("vol", 1), ["gal"] = ("vol", 3.78541), ["cup"] = ("vol", 0.24),
        ["b"] = ("data", 1), ["kb"] = ("data", 1024), ["mb"] = ("data", 1048576), ["gb"] = ("data", 1073741824d), ["tb"] = ("data", 1099511627776d),
        ["s"] = ("time", 1), ["min"] = ("time", 60), ["h"] = ("time", 3600), ["d"] = ("time", 86400), ["wk"] = ("time", 604800),
        ["kmh"] = ("speed", 1 / 3.6), ["mph"] = ("speed", 0.44704), ["ms"] = ("speed", 1),
        ["c"] = ("temp", 0), ["f"] = ("temp", 0), ["k"] = ("temp", 0),
    };

    [GeneratedRegex(@"^\s*(-?[\d.,]+)\s*([a-z]+)\s+(?:to|in)\s+([a-z]+)\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex Pattern();

    public static bool TryConvert(string query, out string result)
    {
        result = "";
        var m = Pattern().Match(query ?? "");
        if (!m.Success) return false;
        if (!double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return false;
        string from = m.Groups[2].Value, to = m.Groups[3].Value;
        if (!Units.TryGetValue(from, out var a) || !Units.TryGetValue(to, out var b) || a.Dim != b.Dim) return false;
        double r = a.Dim == "temp" ? ConvertTemp(v, from.ToLowerInvariant(), to.ToLowerInvariant()) : v * a.Factor / b.Factor;
        result = $"{Calculator.Format(Math.Round(r, 6))} {to}";
        return true;
    }

    private static double ConvertTemp(double v, string from, string to)
    {
        double c = from switch { "f" => (v - 32) * 5 / 9, "k" => v - 273.15, _ => v };
        return to switch { "f" => c * 9 / 5 + 32, "k" => c + 273.15, _ => c };
    }
}
