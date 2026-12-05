using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Refunds.Requests;
using SportManagement.DTOs.SportCenters;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class SportCenterService : ISportCenterService
    {
        private readonly ISportCenterRepository _sportCenterRepository;
        private readonly IUserRepository _userRepository;
        private readonly INotificationService _notificationService;
        private readonly IRefundService _refundService;
        private readonly ILogger<SportCenterService> _logger;
        private const string SuspensionCancellationReason = "Sport center suspended";

        public SportCenterService(ISportCenterRepository sportCenterRepository, IUserRepository userRepository, INotificationService notificationService, IRefundService refundService, ILogger<SportCenterService> logger)
        {
            _sportCenterRepository = sportCenterRepository;
            _userRepository = userRepository;
            _notificationService = notificationService;
            _refundService = refundService;
            _logger = logger;
        }

        public async Task<SportCenterResponseDto?> GetActiveDetailAsync(Guid centerId)
        {
            var center = await _sportCenterRepository.GetActiveDetailAsync(centerId);
            return center == null ? null : await ToDetailDtoAsync(center, f => f.Status == FieldStatus.Active);
        }

        public async Task<PagedResultDto<SportCenterResponseDto>> SearchActiveAsync(string? keyword, PaginationParams parameters)
        {
            var (items, total) = await _sportCenterRepository.SearchActiveAsync(keyword, parameters.PageNumber, parameters.PageSize);

            return new PagedResultDto<SportCenterResponseDto>(items.Select(i => ToDto(i)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task<IEnumerable<SportCenterResponseDto>> GetByOwnerAsync(Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            return (await _sportCenterRepository.GetByOwnerAsync(ownerId)).Select(i => ToDto(i)).ToList();
        }

        public async Task<SportCenterResponseDto?> GetOwnerDetailAsync(Guid centerId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            var center = await _sportCenterRepository.GetOwnerDetailAsync(centerId, ownerId);
            return center == null ? null : await ToDetailDtoAsync(center, _ => true);
        }

        public async Task<SportCenterResponseDto> CreateAsync(Guid ownerId, CreateSportCenterDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureOwnerIsActiveAsync(ownerId);

            var (name, address) = ValidateText(request.CenterName, request.Address);

            var entity = new SportCenters
            {
                Id = Guid.NewGuid(),
                OwnerId = ownerId,
                CenterName = name,
                Address = address,
                Description = request.Description?.Trim(),
                Status = SportCenterStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            await _sportCenterRepository.AddAsync(entity);
            return ToDto(entity, null, 0, _ => true);
        }

        public async Task<SportCenterResponseDto> UpdateAsync(Guid centerId, Guid ownerId, UpdateSportCenterDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureOwnerIsActiveAsync(ownerId);

            var center = await GetOwnedCenterAsync(centerId, ownerId);
            var (name, address) = ValidateText(request.CenterName, request.Address);

            center.CenterName = name;
            center.Address = address;
            center.Description = request.Description?.Trim();

            await _sportCenterRepository.UpdateAsync(center);
            return await ToDetailDtoAsync(center, _ => true);
        }

        public async Task DeleteAsync(Guid centerId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            var center = await GetOwnedCenterAsync(centerId, ownerId);

            if (center.Status == SportCenterStatus.Suspended)
                throw new InvalidOperationException("A suspended sport center cannot be removed.");

            if (await _sportCenterRepository.HasUpcomingConfirmedBookingsAsync(centerId))
                throw new InvalidOperationException("The sport center has upcoming Confirmed bookings and cannot be removed.");

            if (!await _sportCenterRepository.DeleteAsync(centerId, ownerId))
                throw new InvalidOperationException("The sport center can no longer be removed. Please reload and try again.");
        }

        public async Task AddImageAsync(Guid centerId, Guid ownerId, string imageUrl)
        {
            await EnsureOwnerIsActiveAsync(ownerId);

            if (string.IsNullOrWhiteSpace(imageUrl))
                throw new ArgumentException("Image URL cannot be empty.");

            await GetOwnedCenterAsync(centerId, ownerId);

            await _sportCenterRepository.AddImageAsync(new SportCenterImages
            {
                Id = Guid.NewGuid(),
                SportCenterId = centerId,
                ImageUrl = imageUrl.Trim()
            });
        }

        public async Task RemoveImageAsync(Guid centerId, Guid ownerId, Guid imageId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            await GetOwnedCenterAsync(centerId, ownerId);

            if (await _sportCenterRepository.GetImageAsync(imageId, centerId) == null || !await _sportCenterRepository.DeleteImageAsync(imageId, centerId))
                throw new KeyNotFoundException("Image not found.");
        }

        public async Task<PagedResultDto<SportCenterResponseDto>> SearchForAdminAsync(string? keyword, SportCenterStatus? status, PaginationParams parameters)
        {
            var (items, total) = await _sportCenterRepository.SearchForAdminAsync(keyword, status, parameters.PageNumber, parameters.PageSize);
            var result = new List<SportCenterResponseDto>();
            var list = items.ToList();
            var ratings = await _sportCenterRepository.GetRatingsAsync(list.Select(c => c.Id));

            foreach (var center in list)
            {
                ratings.TryGetValue(center.Id, out var r);          // trung tâm chưa có review: (null, 0)
                var dto = ToDto(center, r.Average, r.Count, _ => false);
                dto.Images.Clear();
                result.Add(dto);
            }

            return new PagedResultDto<SportCenterResponseDto>(result, total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task<SportCenterResponseDto?> GetByIdForAdminAsync(Guid centerId)
        {
            var center = await _sportCenterRepository.GetByIdForAdminAsync(centerId);
            return center == null ? null : await ToDetailDtoAsync(center, f => f.Status != FieldStatus.Inactive);
        }

        // Figure 36e: Suspend sport center
        public async Task<int> SuspendAsync(Guid centerId, Guid adminId)
        {
            await RoleGuard.RequireActiveAsync(_userRepository, adminId, "Admin", "Only an active administrator can change a sport center's status.");

            var center = await _sportCenterRepository.GetByIdForAdminAsync(centerId) ?? throw new KeyNotFoundException("Sport center not found.");

            if (center.Status != SportCenterStatus.Active)
                throw new InvalidOperationException("Only an Active sport center can be suspended.");

            // RULE: In one transaction the repository sets Suspended, cancels upcoming Confirmed bookings (which frees their slots)
            // and expires their open recoveries. Refunds and notifications run after the commit.
            var cancelledBookingIds = await _sportCenterRepository.SuspendAsync(centerId, SuspensionCancellationReason)
                ?? throw new InvalidOperationException("The sport center status changed. Please reload and try again.");

            foreach (var bookingId in cancelledBookingIds)
                await RefundSuspendedBookingAsync(bookingId);

            await SafeNotifyAsync(() => _notificationService.NotifySportCenterSuspendedAsync(centerId));
            if (cancelledBookingIds.Count > 0)
                await SafeNotifyAsync(() => _notificationService.NotifyBookingsCancelledBySuspensionAsync(cancelledBookingIds));

            return cancelledBookingIds.Count;
        }

        private async Task RefundSuspendedBookingAsync(Guid bookingId)
        {
            try
            {
                // RULE: Refund the Net Paid Amount; a booking confirmed without payment has nothing to refund.
                if (await _refundService.GetNetPaidAsync(bookingId) <= 0m)
                    return;

                // TEAM-DECISION: RefundInitiatorType has no Suspension value; CourtClosure is the closest system initiator.
                // A system initiator is auto-approved, and a gateway failure is stored as a Failed refund for Admin handling.
                await _refundService.CreateAsync(null, new CreateRefundRequestDto
                {
                    BookingId = bookingId,
                    InitiatorType = RefundInitiatorType.CourtClosure,
                    Reason = SuspensionCancellationReason
                });
            }
            catch (Exception ex)
            {
                // RULE: One failed refund must not stop the other refunds; it is logged for Admin handling (Figure 36e).
                _logger.LogCritical(ex, "The suspension refund for booking {BookingId} failed and requires Admin handling.", bookingId);
            }
        }

        public async Task ReactivateAsync(Guid centerId, Guid adminId)
        {
            await RoleGuard.RequireActiveAsync(_userRepository, adminId, "Admin", "Only an active administrator can change a sport center's status.");

            var center = await _sportCenterRepository.GetByIdForAdminAsync(centerId) ?? throw new KeyNotFoundException("Sport center not found.");

            if (center.Status != SportCenterStatus.Suspended)
                throw new InvalidOperationException("Only a Suspended sport center can be reactivated.");

            if (!await _sportCenterRepository.UnsuspendAsync(centerId))
                throw new InvalidOperationException("The sport center status changed. Please reload and try again.");

            await SafeNotifyAsync(() => _notificationService.NotifySportCenterReactivatedAsync(centerId));
        }

        private async Task<SportCenters> GetOwnedCenterAsync(Guid centerId, Guid ownerId)
        {
            return await _sportCenterRepository.GetByIdAndOwnerAsync(centerId, ownerId) ?? throw new KeyNotFoundException("Sport center not found or you do not own this center.");
        }

        private async Task<SportCenterResponseDto> ToDetailDtoAsync(SportCenters center, Func<Fields, bool> fieldFilter)
        {
            var (avg, count) = await _sportCenterRepository.GetRatingAsync(center.Id);
            return ToDto(center, avg, count, fieldFilter);
        }

        private static (string Name, string Address) ValidateText(string? name, string? address)
        {
            name = name?.Trim();
            address = address?.Trim();

            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("Center name is required.");
            if (string.IsNullOrEmpty(address))
                throw new ArgumentException("Address is required.");

            return (name, address);
        }

        private Task EnsureOwnerIsActiveAsync(Guid ownerId) =>
            RoleGuard.RequireActiveAsync(_userRepository, ownerId, "Owner",
                "Your account is not approved to manage sport centers.");

        private async Task SafeNotifyAsync(Func<Task> notify)
        {
            try { await notify(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Notification failed and was skipped."); }
        }

        private static SportCenterResponseDto ToDto(SportCenterListItem item)
        {
            return new SportCenterResponseDto
            {
                Id = item.Center.Id,
                OwnerId = item.Center.OwnerId,
                CenterName = item.Center.CenterName,
                Address = item.Center.Address,
                Description = item.Center.Description,
                Status = item.Center.Status.ToString() ?? string.Empty,
                CreatedAt = item.Center.CreatedAt,
                ThumbnailUrl = item.ThumbnailUrl,
                AverageRating = item.AverageRating,
                ReviewCount = item.ReviewCount
            };
        }

        private static SportCenterResponseDto ToDto(SportCenters c, double? averageRating, int reviewCount, Func<Fields, bool> fieldFilter)
        {
            return new SportCenterResponseDto
            {
                Id = c.Id,
                OwnerId = c.OwnerId,
                CenterName = c.CenterName,
                Address = c.Address,
                Description = c.Description,
                Status = c.Status.ToString() ?? string.Empty,
                CreatedAt = c.CreatedAt,
                ThumbnailUrl = c.Images.FirstOrDefault()?.ImageUrl,
                AverageRating = averageRating,
                ReviewCount = reviewCount,
                Images = c.Images
                    .Select(i => new SportCenterImageDto { Id = i.Id, ImageUrl = i.ImageUrl })
                    .ToList(),
                Fields = c.Fields
                    .Where(fieldFilter)
                    .OrderBy(f => f.FieldName)
                    .Select(f => ToDto(f))
                    .ToList()
            };
        }

        private static FieldResponseDto ToDto(Fields f)
        {
            return new FieldResponseDto
            {
                Id = f.Id,
                SportCenterId = f.SportCenterId,
                FieldName = f.FieldName,
                FieldType = f.FieldType,
                PricePerSlot = f.PricePerSlot,
                Status = f.Status.ToString() ?? string.Empty,
                CreatedAt = f.CreatedAt
            };
        }
    }
}