namespace AddisEats.Api.Common;

using System.Globalization;

public static class EthiopianFormatting
{
    private static readonly TimeZoneInfo AddisTimeZone = ResolveAddisTimeZone();

    public static string FormatEtb(decimal amount)
    {
        return string.Format(CultureInfo.InvariantCulture, "ETB {0:N2}", amount);
    }

    public static string FormatAddisLocalTime(DateTime utcDateTime)
    {
        var normalizedUtc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);

        var addisTime = TimeZoneInfo.ConvertTimeFromUtc(normalizedUtc, AddisTimeZone);
        return addisTime.ToString("yyyy-MM-dd HH:mm 'EAT (UTC+03:00)'", CultureInfo.InvariantCulture);
    }

    private static TimeZoneInfo ResolveAddisTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Africa/Addis_Ababa");
        }
        catch (TimeZoneNotFoundException)
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById("E. Africa Standard Time");
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.CreateCustomTimeZone("EAT", TimeSpan.FromHours(3), "East Africa Time", "East Africa Time");
            }
        }
    }
}
