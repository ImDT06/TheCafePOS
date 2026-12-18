using System.Globalization;

namespace TheCafePOS_WPF.Core;

public static class CashAmount
{
    public const decimal Maximum = 999999999999m;
    public static bool IsValid(decimal value) => value >= 0 && value <= Maximum && value == decimal.Truncate(value);
    // Null or blank text is simply not an amount: return false like decimal.TryParse, never throw.
    public static bool TryParse(string? text, out decimal value) =>
        decimal.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) && IsValid(value);
}
