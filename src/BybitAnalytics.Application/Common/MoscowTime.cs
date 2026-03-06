using System.Globalization;

namespace BybitAnalytics.Application.Common;

public static class MoscowTime
{
    private static readonly TimeZoneInfo MoscowZone = ResolveMoscowTimeZone();

    public static DateTimeOffset Now => Convert(DateTimeOffset.UtcNow);

    public static DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    public static DateTimeOffset Convert(DateTimeOffset value)
    {
        var utc = value.ToUniversalTime();
        var targetDateTime = TimeZoneInfo.ConvertTimeFromUtc(utc.UtcDateTime, MoscowZone);
        var offset = MoscowZone.GetUtcOffset(targetDateTime);
        return new DateTimeOffset(targetDateTime, offset);
    }

    public static DateTimeOffset ToUtc(DateTimeOffset value) => value.ToUniversalTime();

    private static TimeZoneInfo ResolveMoscowTimeZone()
    {
        string[] candidateIds =
        {
            "Russian Standard Time",
            "Europe/Moscow",
            "Europe/Kirov" // fallback for some distros
        };

        foreach (var id in candidateIds)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
                continue;
            }
            catch (InvalidTimeZoneException)
            {
                continue;
            }
        }

        // Если timezone не найдена, используем фиксированный UTC+3
        return TimeZoneInfo.CreateCustomTimeZone("UTC+3", TimeSpan.FromHours(3), "UTC+3", "UTC+3");
    }
}
