using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using SportManagement.Extensions;
using SportManagement.Models;
using ServiceEntity = SportManagement.Models.Services;

namespace SportManagement.Data;

// Sample data for development and demos. It runs once: only while the database has no sport center and
// none of the sample accounts exists. Everything is saved in one SaveChanges, so it is all-or-nothing.
// Booking dates are relative to the day the seeder runs, so there are always past and upcoming bookings.
// Hold slots are not seeded: they expire within minutes and the background job releases them.
public static partial class DbSeeder
{
    private const string DefaultSamplePassword = "123";
    private const string SampleAdminEmail = "admin@example.com";
    private const string CheckInAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private static async Task SeedSampleDataAsync(AppDbContext context, string password, ILogger logger)
    {
        if (await context.SportCenters.AnyAsync())
            return;

        var sampleEmails = SampleUsers.Select(u => u.Email).ToList();
        if (await context.Users.AnyAsync(user => sampleEmails.Contains(user.Email)))
        {
            logger.LogWarning("Sample accounts already exist but there is no sport center; sample data was not seeded.");
            return;
        }

        var slots = await context.TimeSlots.Where(slot => slot.StartTime != null).OrderBy(slot => slot.StartTime).ToListAsync();
        var roles = await context.Roles.ToDictionaryAsync(role => role.RoleName, role => role.Id, StringComparer.OrdinalIgnoreCase);
        var wards = await context.Wards.Select(ward => new { ward.Code, ward.ProvinceCode }).ToListAsync();
        string? WardIn(string preferredCode, string provinceCode) =>
            wards.FirstOrDefault(w => w.Code == preferredCode)?.Code
            ?? wards.FirstOrDefault(w => w.ProvinceCode == provinceCode)?.Code;

        var adminId = await context.UserRoles
            .Where(userRole => userRole.Role!.RoleName == AdminRole)
            .Select(userRole => (Guid?)userRole.UserId)
            .FirstOrDefaultAsync();

        var builder = new SampleDataBuilder(context, slots, password, adminId);
        builder.Build(roles, WardIn);
        await context.SaveChangesAsync();
        logger.LogInformation("Seeded sample data: {Users} users, {Centers} sport centers, {Fields} fields, {Bookings} bookings. Sample accounts use the password from Seed:SampleData:Password.",
            builder.UserCount, builder.CenterCount, builder.FieldCount, builder.BookingCount);
    }

    private static readonly (string Key, string Name, string Email, string Phone, string Role, UserStatus Status)[] SampleUsers =
    {
        ("owner1", "Nguyễn Văn An", "owner1@example.com", "0901000001", OwnerRole, UserStatus.Active),
        ("owner2", "Trần Thị Bình", "owner2@example.com", "0901000002", OwnerRole, UserStatus.Active),
        ("owner3", "Lê Hoàng Cường", "owner3@example.com", "0901000003", OwnerRole, UserStatus.Pending),
        ("player1", "Phạm Minh Đức", "player1@example.com", "0902000001", PlayerRole, UserStatus.Active),
        ("player2", "Hoàng Thu Hà", "player2@example.com", "0902000002", PlayerRole, UserStatus.Active),
        ("player3", "Vũ Quốc Huy", "player3@example.com", "0902000003", PlayerRole, UserStatus.Active),
        ("player4", "Đặng Ngọc Lan", "player4@example.com", "0902000004", PlayerRole, UserStatus.Active),
        ("player5", "Bùi Thanh Nam", "player5@example.com", "0902000005", PlayerRole, UserStatus.Active),
        ("player6", "Đỗ Khánh Linh", "player6@example.com", "0902000006", PlayerRole, UserStatus.Suspended),
    };

    private sealed class SampleDataBuilder
    {
        private readonly AppDbContext _context;
        private readonly List<TimeSlots> _slots;
        private readonly string _password;
        private readonly Guid? _adminId;
        private readonly DateTime _utcNow = DateTime.UtcNow;
        private readonly DateOnly _today = DateOnly.FromDateTime(AppTime.Now);
        private readonly Dictionary<string, Users> _users = new();
        private readonly Dictionary<string, SportCenters> _centers = new();
        private readonly Dictionary<string, Fields> _fields = new();
        private readonly Dictionary<string, ServiceEntity> _services = new();

        public int UserCount => _users.Count;
        public int CenterCount => _centers.Count;
        public int FieldCount => _fields.Count;
        public int BookingCount { get; private set; }

        public SampleDataBuilder(AppDbContext context, List<TimeSlots> slots, string password, Guid? adminId)
        {
            _context = context;
            _slots = slots;
            _password = password;
            _adminId = adminId;
        }

        public void Build(Dictionary<string, Guid> roles, Func<string, string, string?> wardIn)
        {
            AddUsers(roles);
            AddCentersAndFields(wardIn);
            AddFavorites();
            AddBookings();
            AddAccountNotifications();
        }

        // ---------- Users ----------
        private void AddUsers(Dictionary<string, Guid> roles)
        {
            var createdDaysAgo = 120;
            foreach (var sample in SampleUsers)
            {
                var user = NewUser(sample.Name, sample.Email, sample.Phone, _password, sample.Status, _utcNow.AddDays(-createdDaysAgo));
                createdDaysAgo -= 5;
                _context.Users.Add(user);
                _context.UserRoles.Add(new UserRoles { UserId = user.Id, RoleId = roles[sample.Role] });
                _users[sample.Key] = user;
            }
        }

        // ---------- Sport centers, fields, services ----------
        private void AddCentersAndFields(Func<string, string, string?> wardIn)
        {
            var saoMai = AddCenter("saomai", "owner1", "Trung tâm Thể thao Sao Mai", "120 Nguyễn Văn Trỗi", wardIn("27094", "79"),
                "Cụm sân bóng đá cỏ nhân tạo có mái che, bãi giữ xe rộng, mở cửa từ 6:00 đến 22:00.", SportCenterStatus.Active);
            AddField(saoMai, "saomai-5a", "Sân 5A", "Bóng đá 5 người", 300_000m);
            AddField(saoMai, "saomai-5b", "Sân 5B", "Bóng đá 5 người", 300_000m);
            AddField(saoMai, "saomai-7", "Sân 7", "Bóng đá 7 người", 500_000m);
            AddService(saoMai, "saomai-water", "Nước suối", "Đồ uống", 10_000m, "Chai 500ml");
            AddService(saoMai, "saomai-energy", "Nước tăng lực", "Đồ uống", 20_000m, "Lon 250ml");
            AddService(saoMai, "saomai-ball", "Thuê bóng", "Thuê dụng cụ", 30_000m, "Bóng số 5, thuê theo lượt");
            AddService(saoMai, "saomai-bib", "Áo bib", "Thuê dụng cụ", 50_000m, "Bộ 7 áo phân đội");

            var thuDuc = AddCenter("thuduc", "owner1", "Câu lạc bộ Thủ Đức Xanh", "15 Võ Văn Ngân", wardIn("26800", "79"),
                "Sân tennis mặt cứng tiêu chuẩn và sân pickleball, có huấn luyện viên theo yêu cầu.", SportCenterStatus.Active);
            AddField(thuDuc, "thuduc-tennis1", "Tennis 1", "Tennis", 250_000m);
            AddField(thuDuc, "thuduc-tennis2", "Tennis 2", "Tennis", 250_000m);
            AddField(thuDuc, "thuduc-pickle1", "Pickleball 1", "Pickleball", 150_000m, FieldStatus.Maintenance);
            AddField(thuDuc, "thuduc-pickle2", "Pickleball 2", "Pickleball", 150_000m);
            AddService(thuDuc, "thuduc-water", "Nước suối", "Đồ uống", 10_000m, "Chai 500ml");
            AddService(thuDuc, "thuduc-racket", "Thuê vợt", "Thuê dụng cụ", 40_000m, "Vợt tennis hoặc pickleball");
            AddService(thuDuc, "thuduc-balls", "Hộp bóng tennis", "Dụng cụ", 60_000m, "Hộp 4 quả");

            var hoGuom = AddCenter("hoguom", "owner2", "Nhà thi đấu Cầu lông Hồ Gươm", "8 Hàng Bài", wardIn("00070", "01"),
                "4 sân cầu lông thảm tiêu chuẩn thi đấu, điều hòa, phòng thay đồ.", SportCenterStatus.Active);
            AddField(hoGuom, "hoguom-1", "Sân cầu lông 1", "Cầu lông", 100_000m);
            AddField(hoGuom, "hoguom-2", "Sân cầu lông 2", "Cầu lông", 100_000m);
            AddField(hoGuom, "hoguom-3", "Sân cầu lông 3", "Cầu lông", 100_000m);
            AddField(hoGuom, "hoguom-4", "Sân cầu lông 4 (VIP)", "Cầu lông", 140_000m);
            AddService(hoGuom, "hoguom-water", "Nước suối", "Đồ uống", 10_000m, "Chai 500ml");
            AddService(hoGuom, "hoguom-racket", "Thuê vợt cầu lông", "Thuê dụng cụ", 30_000m, null);
            AddService(hoGuom, "hoguom-shuttle", "Ống cầu lông", "Dụng cụ", 220_000m, "Ống 12 quả");

            var songHan = AddCenter("songhan", "owner2", "Trung tâm Pickleball Sông Hàn", "35 Võ Nguyên Giáp", wardIn("20263", "48"),
                "Sân pickleball và sân bóng mini gần biển Mỹ Khê.", SportCenterStatus.Active);
            AddField(songHan, "songhan-pa", "Pickleball A", "Pickleball", 140_000m);
            AddField(songHan, "songhan-pb", "Pickleball B", "Pickleball", 140_000m);
            AddField(songHan, "songhan-mini", "Sân bóng mini", "Bóng đá 5 người", 280_000m);
            AddService(songHan, "songhan-water", "Nước suối", "Đồ uống", 10_000m, "Chai 500ml");
            AddService(songHan, "songhan-paddle", "Thuê vợt pickleball", "Thuê dụng cụ", 35_000m, null);

            var cauGiay = AddCenter("caugiay", "owner2", "Sân bóng Cầu Giấy", "102 Trần Duy Hưng", wardIn("00166", "01"),
                "Tạm ngừng hoạt động để kiểm tra.", SportCenterStatus.Suspended);
            AddField(cauGiay, "caugiay-1", "Sân 1", "Bóng đá 5 người", 320_000m);
            AddService(cauGiay, "caugiay-water", "Nước suối", "Đồ uống", 10_000m, null);
        }

        private SportCenters AddCenter(string key, string ownerKey, string name, string address, string? wardCode, string description, SportCenterStatus status)
        {
            var center = new SportCenters
            {
                OwnerId = _users[ownerKey].Id,
                CenterName = name,
                Address = address,
                WardCode = wardCode,
                Description = description,
                Status = status,
                CreatedAt = _utcNow.AddDays(-90 + _centers.Count * 3)
            };
            _context.SportCenters.Add(center);
            for (var index = 1; index <= 3; index++)
                _context.SportCenterImages.Add(new SportCenterImages { SportCenterId = center.Id, ImageUrl = $"https://picsum.photos/seed/{key}-{index}/1200/800" });
            _centers[key] = center;
            return center;
        }

        private void AddField(SportCenters center, string key, string name, string type, decimal price, FieldStatus status = FieldStatus.Active)
        {
            var field = new Fields
            {
                SportCenterId = center.Id,
                FieldName = name,
                FieldType = type,
                PricePerSlot = price,
                Status = status,
                CreatedAt = center.CreatedAt.AddHours(1)
            };
            _context.Fields.Add(field);
            _fields[key] = field;
        }

        // Every service of a center is offered on all of its fields.
        private void AddService(SportCenters center, string key, string name, string type, decimal price, string? description)
        {
            var service = new ServiceEntity
            {
                SportCenterId = center.Id,
                ServiceName = name,
                Type = type,
                Price = price,
                Description = description,
                Status = ServiceStatus.Active,
                CreatedAt = center.CreatedAt.AddHours(2)
            };
            _context.Services.Add(service);
            _services[key] = service;
            foreach (var field in _fields.Values.Where(f => f.SportCenterId == center.Id))
                _context.FieldServices.Add(new FieldServices { FieldId = field.Id, ServiceId = service.Id });
        }

        private void AddFavorites()
        {
            foreach (var (userKey, centerKey) in new[] { ("player1", "saomai"), ("player1", "hoguom"), ("player2", "saomai"), ("player3", "thuduc"), ("player4", "songhan") })
                _context.FavoriteSportCenters.Add(new FavoriteSportCenters { UserId = _users[userKey].Id, SportCenterId = _centers[centerKey].Id, CreatedAt = _utcNow.AddDays(-20) });
        }

        // ---------- Bookings and everything that hangs off them ----------
        private void AddBookings()
        {
            // Past bookings.
            var b1 = Book("player1", "saomai-5a", -14, 18, 2, BookingStatus.Completed, ("saomai-water", 4), ("saomai-bib", 1));
            Pay(b1, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            Review(b1, 5, "Sân cỏ mới, đèn sáng, nhân viên nhiệt tình.");
            Notify(b1.UserId, NotificationTypes.BookingCompleted, "Hoàn thành lượt đặt sân", "Cảm ơn bạn đã chơi tại Trung tâm Thể thao Sao Mai. Hãy để lại đánh giá nhé!", b1, isRead: true);

            var b2 = Book("player2", "saomai-7", -10, 19, 2, BookingStatus.Completed, ("saomai-water", 10));
            Pay(b2, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            Review(b2, 4, "Sân rộng, giá hợp lý. Bãi xe hơi chật giờ cao điểm.");

            var b3 = Book("player3", "thuduc-tennis1", -9, 7, 2, BookingStatus.Completed, ("thuduc-racket", 2));
            Pay(b3, PaymentMethod.Cash, PaymentStatus.Succeeded);
            Review(b3, 5, "Mặt sân tốt, buổi sáng mát mẻ.");

            var b4 = Book("player1", "hoguom-1", -7, 20, 1, BookingStatus.Completed, ("hoguom-shuttle", 1));
            Pay(b4, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            Review(b4, 4, "Sân sạch, có điều hòa.");

            var b5 = Book("player4", "songhan-pa", -6, 17, 2, BookingStatus.Completed);
            Pay(b5, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            Review(b5, 3, "Sân ổn nhưng đèn buổi tối hơi tối.");

            var b6 = Book("player5", "hoguom-2", -5, 19, 2, BookingStatus.Completed, ("hoguom-racket", 2));
            Pay(b6, PaymentMethod.VNPay, PaymentStatus.Succeeded);

            var b7 = Book("player2", "saomai-5b", -4, 18, 1, BookingStatus.NoShow);
            Pay(b7, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            Notify(b7.UserId, NotificationTypes.BookingNoShow, "Bạn đã vắng mặt", "Lượt đặt Sân 5B đã được ghi nhận vắng mặt.", b7);

            var b8 = Book("player3", "songhan-pa", -3, 6, 1, BookingStatus.Cancelled);
            var p8 = Pay(b8, PaymentMethod.VNPay, PaymentStatus.Refunded);
            b8.CancelledAt = b8.CreatedAt.AddHours(5);
            b8.CancellationReason = "Bận việc đột xuất";
            AddRefund(p8, p8.Amount, "Bận việc đột xuất", RefundStatus.Succeeded, b8.CancelledAt.Value);
            Notify(b8.UserId, NotificationTypes.RefundProcessed, "Hoàn tiền thành công", $"Đã hoàn {p8.Amount:N0} VND cho lượt đặt sân đã huỷ.", b8, isRead: true);

            var b9 = Book("player4", "saomai-5a", -2, 20, 1, BookingStatus.Expired);
            Pay(b9, PaymentMethod.VNPay, PaymentStatus.Expired);

            // Upcoming bookings.
            var b10 = Book("player1", "saomai-5a", 1, 18, 2, BookingStatus.Confirmed, ("saomai-water", 4));
            Pay(b10, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            Notify(b10.UserId, NotificationTypes.PaymentSucceeded, "Thanh toán thành công", $"Đã thanh toán {b10.TotalPrice:N0} VND qua VNPay.", b10, isRead: true);
            Notify(b10.UserId, NotificationTypes.BookingConfirmed, "Đặt sân thành công", "Sân 5A - Trung tâm Thể thao Sao Mai đã được xác nhận.", b10);

            var b11 = Book("player2", "thuduc-tennis2", 2, 6, 2, BookingStatus.Confirmed, ("thuduc-balls", 1));
            Pay(b11, PaymentMethod.Cash, PaymentStatus.Succeeded);

            var b12 = Book("player3", "hoguom-3", 2, 19, 2, BookingStatus.Confirmed, ("hoguom-water", 4));
            Pay(b12, PaymentMethod.VNPay, PaymentStatus.Succeeded);

            var b13 = Book("player4", "songhan-mini", 3, 18, 1, BookingStatus.Confirmed);
            Pay(b13, PaymentMethod.VNPay, PaymentStatus.Succeeded);

            var b14 = Book("player5", "saomai-7", 4, 19, 2, BookingStatus.Confirmed, ("saomai-ball", 1), ("saomai-bib", 1));
            Pay(b14, PaymentMethod.BankTransfer, PaymentStatus.Succeeded);
            Notify(_centers["saomai"].OwnerId, NotificationTypes.BookingCreated, "Có lượt đặt sân mới", "Sân 7 vừa được đặt.", b14);

            // A paid booking on a field under maintenance, with an alternative offered to the player.
            var b15 = Book("player1", "thuduc-pickle1", 3, 17, 2, BookingStatus.RecoveryRequired);
            Pay(b15, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            var recovery = AddRecovery(b15, "thuduc-pickle2");
            Notify(b15.UserId, NotificationTypes.RecoveryOptionsAvailable, "Sân bạn đặt đang bảo trì",
                "Pickleball 1 đang bảo trì. Bạn có thể chuyển sang Pickleball 2 cùng khung giờ hoặc nhận hoàn tiền.", b15, recovery: recovery);

            // A cancelled upcoming booking whose refund waits for an admin decision.
            var b16 = Book("player2", "hoguom-1", 5, 20, 1, BookingStatus.Cancelled);
            var p16 = Pay(b16, PaymentMethod.VNPay, PaymentStatus.Succeeded);
            b16.CancelledAt = _utcNow.AddHours(-1);
            b16.CancellationReason = "Đổi lịch thi đấu";
            AddRefund(p16, p16.Amount, "Đổi lịch thi đấu", RefundStatus.Pending, b16.CancelledAt.Value);
            Notify(b16.UserId, NotificationTypes.BookingCancelled, "Đã huỷ lượt đặt sân", "Yêu cầu hoàn tiền của bạn đang chờ xử lý.", b16);
        }

        private Bookings Book(string userKey, string fieldKey, int dayOffset, int startHour, int slotCount, BookingStatus status, params (string Service, int Quantity)[] extras)
        {
            var field = _fields[fieldKey];
            var first = _slots.FindIndex(slot => slot.StartTime == new TimeOnly(startHour, 0));
            if (first < 0 || first + slotCount > _slots.Count)
                throw new InvalidOperationException($"Sample booking needs {slotCount} time slot(s) from {startHour}:00, which the TimeSlots table does not have.");

            var date = _today.AddDays(dayOffset);
            // Past bookings were made a few days ahead; upcoming ones were made in the last two days.
            var createdAt = dayOffset < 0
                ? date.ToDateTime(new TimeOnly(9, 0)).AddDays(-3).AddHours(-7)
                : _utcNow.AddDays(-1 - BookingCount % 2).AddMinutes(-BookingCount * 7);

            var booking = new Bookings
            {
                UserId = _users[userKey].Id,
                FieldId = field.Id,
                BookingDate = date,
                Status = status,
                CheckInCode = NewCheckInCode(),
                CreatedAt = createdAt
            };
            _context.Bookings.Add(booking);
            foreach (var slot in _slots.Skip(first).Take(slotCount))
                _context.BookingSlots.Add(new BookingSlots { BookingId = booking.Id, SlotId = slot.Id });

            var total = field.PricePerSlot!.Value * slotCount;
            foreach (var (serviceKey, quantity) in extras)
            {
                var service = _services[serviceKey];
                _context.BookingServices.Add(new BookingServices { BookingId = booking.Id, ServiceId = service.Id, Quantity = quantity, Price = service.Price });
                total += service.Price * quantity;
            }
            booking.TotalPrice = total;
            BookingCount++;
            return booking;
        }

        private Payments Pay(Bookings booking, PaymentMethod method, PaymentStatus status)
        {
            var paid = status is PaymentStatus.Succeeded or PaymentStatus.Refunded or PaymentStatus.RefundPending;
            var viaGateway = method == PaymentMethod.VNPay;
            var payment = new Payments
            {
                BookingId = booking.Id,
                Amount = booking.TotalPrice,
                PaymentMethod = method,
                Status = status,
                CreatedAt = booking.CreatedAt.AddMinutes(1),
                ExpiresAt = viaGateway ? booking.CreatedAt.AddMinutes(16) : null,
                PaidAt = paid ? booking.CreatedAt.AddMinutes(3) : null,
                GatewayTransactionNo = viaGateway && paid ? RandomDigits(8) : null,
                GatewayResponseCode = viaGateway && paid ? "00" : status == PaymentStatus.Expired ? "24" : null
            };
            _context.Payments.Add(payment);
            return payment;
        }

        private void AddRefund(Payments payment, decimal amount, string reason, RefundStatus status, DateTime createdAt)
        {
            var succeeded = status == RefundStatus.Succeeded;
            _context.Refunds.Add(new Refund
            {
                PaymentId = payment.Id,
                Amount = amount,
                // Same "[RefundMeta:<initiator>:<full>]" prefix RefundService writes; 1 = player cancellation.
                Reason = $"[RefundMeta:1:{(amount >= payment.Amount ? 1 : 0)}]{reason}",
                Status = status,
                CreatedAt = createdAt,
                ReviewedBy = succeeded ? _adminId : null,
                ReviewedAt = succeeded ? createdAt.AddHours(2) : null,
                RefundedAt = succeeded ? createdAt.AddHours(2).AddMinutes(1) : null,
                GatewayTransactionNo = succeeded ? RandomDigits(8) : null,
                GatewayResponseCode = succeeded ? "00" : null
            });
        }

        private BookingRecoveries AddRecovery(Bookings booking, string alternativeFieldKey)
        {
            var bookingSlots = _context.BookingSlots.Local.Where(slot => slot.BookingId == booking.Id).Select(slot => slot.SlotId).ToList();
            var start = _slots.Where(slot => bookingSlots.Contains(slot.Id)).Min(slot => slot.StartTime)!.Value;
            var recovery = new BookingRecoveries
            {
                BookingId = booking.Id,
                Reason = "Sân đang bảo trì hệ thống đèn.",
                Status = BookingRecoveryStatus.OptionsAvailable,
                CreatedAt = _utcNow.AddHours(-2),
                // Like BookingRecoveryService: the recovery expires when the booking starts (Vietnam local time).
                ExpiresAt = booking.BookingDate!.Value.ToDateTime(start)
            };
            _context.BookingRecoveries.Add(recovery);

            var alternative = _fields[alternativeFieldKey];
            var price = alternative.PricePerSlot!.Value * bookingSlots.Count;
            var originalPrice = _fields.Values.First(f => f.Id == booking.FieldId).PricePerSlot!.Value * bookingSlots.Count;
            var option = new RecoveryOptions
            {
                RecoveryId = recovery.Id,
                FieldId = alternative.Id,
                OriginalFieldId = booking.FieldId,
                BookingDate = booking.BookingDate,
                Price = price,
                PriceDifference = price - originalPrice,
                Score = 95,
                Status = RecoveryOptionStatus.Available,
                CreatedAt = recovery.CreatedAt
            };
            _context.RecoveryOptions.Add(option);
            foreach (var slotId in bookingSlots)
                _context.RecoveryOptionSlots.Add(new RecoveryOptionSlots { RecoveryOptionId = option.Id, SlotId = slotId });
            return recovery;
        }

        private void Review(Bookings booking, int rating, string comment)
        {
            var field = _fields.Values.First(f => f.Id == booking.FieldId);
            _context.Reviews.Add(new Reviews
            {
                UserId = booking.UserId,
                SportCenterId = field.SportCenterId,
                BookingId = booking.Id,
                Rating = rating,
                Comment = comment,
                CreatedAt = booking.BookingDate!.Value.ToDateTime(new TimeOnly(23, 0)).AddHours(-7)
            });
        }

        private void AddAccountNotifications()
        {
            foreach (var key in new[] { "owner1", "owner2" })
                Notify(_users[key].Id, NotificationTypes.OwnerApproved, "Tài khoản chủ sân đã được duyệt", "Bạn có thể bắt đầu tạo sân và nhận đặt sân.", isRead: true);
            Notify(_users["owner3"].Id, NotificationTypes.RegistrationSucceeded, "Đăng ký thành công", "Tài khoản chủ sân của bạn đang chờ quản trị viên duyệt.");
            Notify(_users["owner2"].Id, NotificationTypes.SportCenterSuspended, "Sân bị tạm ngừng", "Sân bóng Cầu Giấy đã bị tạm ngừng hoạt động để kiểm tra.");
            foreach (var key in new[] { "player1", "player2", "player3", "player4", "player5" })
                Notify(_users[key].Id, NotificationTypes.RegistrationSucceeded, "Chào mừng bạn", "Tài khoản của bạn đã được tạo thành công.", isRead: true);
        }

        private void Notify(Guid userId, NotificationTypes type, string title, string description, Bookings? booking = null, BookingRecoveries? recovery = null, bool isRead = false)
        {
            _context.Notifications.Add(new Notifications
            {
                UserId = userId,
                Type = (int)type,
                Title = title,
                Description = description,
                BookingId = booking?.Id,
                RecoveryId = recovery?.Id,
                IsRead = isRead,
                Status = NotificationStatus.Sent,
                CreatedAt = recovery?.CreatedAt ?? booking?.CancelledAt ?? booking?.CreatedAt.AddMinutes(4) ?? _utcNow.AddDays(-30)
            });
        }

        private static string NewCheckInCode()
        {
            var code = new char[8];
            for (var index = 0; index < code.Length; index++)
                code[index] = CheckInAlphabet[RandomNumberGenerator.GetInt32(CheckInAlphabet.Length)];
            return new string(code);
        }

        private static string RandomDigits(int length) =>
            string.Concat(Enumerable.Range(0, length).Select(_ => (char)('0' + RandomNumberGenerator.GetInt32(10))));
    }
}
