using System.Globalization;

namespace Maximus.Infrastructure.Sql.Sinks;

/// <summary>
/// Parses the date, timestamp and duration strings WinCC hands over through OPC DA.
///
/// <para><b>Why this is not just DateTime.TryParse.</b> WinCC does not emit one format. Observed
/// live on the MP350 line, from tags feeding the same table on the same trigger:</para>
/// <list type="bullet">
///   <item><description><c>Maximus.Prod_Prime_Start_Time</c> → <c>2026/7/22 11:54:54</c></description></item>
///   <item><description><c>Maximus.Alarm_Filter_Start_Time</c> → <c>2026-7-22 11:54:49.000</c></description></item>
///   <item><description><c>Maximus.SummaryPathTime</c> → <c>22/07/2026 11:54:54</c></description></item>
///   <item><description><c>Maximus.SeqDurationProd</c> → <c>30-12-1899 00:01:36</c></description></item>
/// </list>
///
/// <para>InvariantCulture parses the first two and rejects the third, because it reads
/// <c>22/07</c> as month 22. That rejection is why <c>BatchSummary.PathStartTimeUtc</c> was NULL
/// and the batch report's process grid printed a blank Start Time.</para>
///
/// <para><b>The 1899 case is the dangerous one.</b> A WinCC DATE tag carrying a DURATION arrives
/// as the OLE Automation epoch plus the elapsed time: <c>30-12-1899 00:01:36</c> means one minute
/// thirty-six seconds. Parsing it as a date and storing it would put an 1899 timestamp in a GMP
/// record; rejecting it — the old behaviour — lost Duration, Prime_PT, Prime_ET and Run_ET on
/// every single write. Neither is acceptable, so it is detected and returned as elapsed time.</para>
/// </summary>
public static class WinCcTimeParsing
{
    /// <summary>
    /// Accepted formats, most specific first.
    ///
    /// <para><b>Order is load-bearing.</b> <c>d/M/yyyy</c> is tried before any <c>M/d/yyyy</c>
    /// form. Both match "07/08/2026" but they disagree about whether it is 7 August or 8 July,
    /// and the wrong one fails silently on every day of the month below 13 — the worst possible
    /// defect shape in a batch record. Every WinCC tag on this line that uses slashes with the
    /// day first is day-first, so day-first wins; no month-first slash format is listed at all,
    /// deliberately.</para>
    /// </summary>
    private static readonly string[] SourceFormats =
    {
        "yyyy/M/d H:mm:ss.fff",  "yyyy/M/d H:mm:ss",
        "yyyy-M-d H:mm:ss.fff",  "yyyy-M-d H:mm:ss",
        "yyyy-MM-dd HH:mm:ss.fff","yyyy-MM-dd HH:mm:ss",
        "d/M/yyyy H:mm:ss.fff",  "d/M/yyyy H:mm:ss",
        "dd/MM/yyyy HH:mm:ss.fff","dd/MM/yyyy HH:mm:ss",
        "d-M-yyyy H:mm:ss",      "dd-MM-yyyy HH:mm:ss",
        "yyyy/M/d",              "yyyy-M-d",
        "d/M/yyyy",              "dd/MM/yyyy",
        "d-M-yyyy",              "dd-MM-yyyy",
    };

    /// <summary>
    /// The OLE Automation epoch. Anything landing on this exact date is an elapsed time, not a
    /// point in time.
    /// </summary>
    private static readonly DateTime OaEpoch = new(1899, 12, 30);

    /// <summary>en-GB as the fallback: day-first, matching the site locale and the PLC's output.</summary>
    private static readonly CultureInfo Fallback = CultureInfo.GetCultureInfo("en-GB");

    /// <summary>
    /// Attempts to parse a raw WinCC value.
    /// </summary>
    /// <param name="raw">The value as delivered, quotes and whitespace included.</param>
    /// <param name="value">The parsed instant. Meaningless when <paramref name="isDuration"/> is true.</param>
    /// <param name="elapsed">The elapsed time, when the value is a duration.</param>
    /// <param name="isDuration">True when the value carried the OLE epoch and is an elapsed time.</param>
    /// <returns>False only when the string is not a time value at all.</returns>
    public static bool TryParse(string? raw, out DateTime value, out TimeSpan elapsed, out bool isDuration)
    {
        value = default;
        elapsed = default;
        isDuration = false;

        if (string.IsNullOrWhiteSpace(raw)) return false;

        // WinCC string tags arrive wrapped in quotes through the OPC layer.
        var s = raw.Trim().Trim('"').Trim();
        if (s.Length == 0) return false;

        if (!DateTime.TryParseExact(s, SourceFormats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out value)
            && !DateTime.TryParse(s, Fallback, DateTimeStyles.None, out value)
            && !DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out value))
        {
            return false;
        }

        if (value.Date == OaEpoch)
        {
            isDuration = true;
            elapsed = value.TimeOfDay;
        }

        return true;
    }

    /// <summary>
    /// Parses a value destined for a timestamp column. Returns false for a duration: a duration
    /// reaching a DateTimeOffset column means the mapping points at the wrong column, and storing
    /// an 1899 date would be worse than leaving it NULL and saying so in the log.
    /// </summary>
    public static bool TryParseTimestamp(string? raw, out DateTimeOffset value, out bool wasDuration)
    {
        value = default;

        if (!TryParse(raw, out var dt, out _, out wasDuration) || wasDuration)
            return false;

        // WinCC hands over local wall-clock with no offset. Treated as unspecified and stamped
        // with zero offset, matching how the rest of this pipeline stores DateTimeOffset.
        value = new DateTimeOffset(DateTime.SpecifyKind(dt, DateTimeKind.Unspecified), TimeSpan.Zero);
        return true;
    }

    /// <summary>
    /// Parses a value destined for a duration column. Accepts the 1899 form directly, and also
    /// accepts a bare <c>HH:mm:ss</c> in case a site retypes the tag later.
    /// </summary>
    public static bool TryParseDuration(string? raw, out TimeSpan elapsed)
    {
        elapsed = default;

        if (TryParse(raw, out var dt, out var e, out var isDuration))
        {
            elapsed = isDuration ? e : dt.TimeOfDay;
            return true;
        }

        var s = raw?.Trim().Trim('"').Trim();
        return !string.IsNullOrEmpty(s)
            && TimeSpan.TryParse(s, CultureInfo.InvariantCulture, out elapsed);
    }
}