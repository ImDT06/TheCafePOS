namespace TheCafePOS_WPF.Core;

// The shop's clock: Vietnam time whatever time zone Windows is set to. Everything the business dates
// (orders, shifts, refunds, cash entries, stock, held orders, labels, reports) reads it, so they always agree on the day
// even on a till whose time zone was set wrong. Durations that never meet a business date (login lockouts, session
// expiry) use UTC, and backups compare file times with the machine clock, which the file system also uses.
public static class CafeClock
{
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

    // Tests pin the instant to check that every part of the app follows this clock, not the machine's.
    internal static Func<DateTimeOffset> UtcNow { get; set; } = () => DateTimeOffset.UtcNow;

    public static DateTime Now => TimeZoneInfo.ConvertTime(UtcNow(), Zone).DateTime;
    public static DateTime Today => Now.Date;
}
