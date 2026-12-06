namespace SportManagement.Extensions;

public static class AppTime
{
    private static readonly TimeZoneInfo VietnamZone = ResolveVietnamZone();
    public static DateTime Now => DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, VietnamZone), DateTimeKind.Unspecified);
    private static TimeZoneInfo ResolveVietnamZone()
    {
        foreach (var id in new[] { "Asia/Ho_Chi_Minh", "SE Asia Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
                return zone;
        }
        return TimeZoneInfo.CreateCustomTimeZone("UTC+07", TimeSpan.FromHours(7), "Vietnam", "Vietnam");
    }
}
