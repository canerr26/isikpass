using IsikPass.Api.Hosting;
using Microsoft.Extensions.Options;

namespace IsikPass.Api.Web;

// Single source of "now". Stores UTC; calendar dates follow the campus time zone.
public sealed class Clock(TimeProvider time, IOptions<AppOptions> options)
{
    private readonly TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZone);

    public DateTime Now => time.GetUtcNow().UtcDateTime;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(Now, zone));

    public DateTime StartOfDayUtc(DateOnly date) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(TimeOnly.MinValue), zone);

    // Client times are UTC (contract); offsets are honoured, missing ones mean UTC.
    public static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
