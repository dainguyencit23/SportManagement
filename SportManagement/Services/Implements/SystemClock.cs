using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements;
// Cung cấp thời gian hiện tại cho mọi service, gồm hai loại: giờ UTC (để lưu DB, tính hết hạn)
//  và giờ Việt Nam (để xác định “hôm nay”, slot đã bắt đầu, khung giờ check-in).
//  Nó tự chọn tên múi giờ phù hợp: SE Asia Standard Time trên Windows và Asia/Ho_Chi_Minh trên Linux.
public sealed class SystemClock : IClock
{
    private static readonly TimeZoneInfo VenueTimeZone = FindVenueTimeZone();

    public DateTime UtcNow => DateTime.UtcNow;
    public DateTime LocalNow => TimeZoneInfo.ConvertTimeFromUtc(UtcNow, VenueTimeZone);
    public DateOnly LocalToday => DateOnly.FromDateTime(LocalNow);

    private static TimeZoneInfo FindVenueTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Ho_Chi_Minh");
        }
    }
}
