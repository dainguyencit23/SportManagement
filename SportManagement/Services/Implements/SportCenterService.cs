using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Page;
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
        private readonly ILogger<SportCenterService> _logger;

        public SportCenterService(
            ISportCenterRepository sportCenterRepository,
            IUserRepository userRepository,
            INotificationService notificationService,
            ILogger<SportCenterService> logger)
        {
            _sportCenterRepository = sportCenterRepository;
            _userRepository = userRepository;
            _notificationService = notificationService;
            _logger = logger;
        }

        // ---------------- Player / public ----------------

        public async Task<SportCenterResponseDto?> GetByIdAsync(Guid centerId)
        {
            var center = await _sportCenterRepository.GetByIdAsync(centerId);   // Active only, with images
            return center == null ? null : await ToDetailDtoAsync(center, f => f.Status == FieldStatus.Active);
        }

        public async Task<SportCenterResponseDto?> GetActiveDetailAsync(Guid centerId)
        {
            var center = await _sportCenterRepository.GetActiveDetailAsync(centerId);
            // Players only see bookable fields; Maintenance fields stay hidden.
            return center == null ? null : await ToDetailDtoAsync(center, f => f.Status == FieldStatus.Active);
        }

        public async Task<PagedResultDto<SportCenterResponseDto>> SearchActiveAsync(
            string? keyword, PaginationParams parameters)
        {
            var (items, total) = await _sportCenterRepository.SearchActiveAsync(
                keyword, parameters.PageNumber, parameters.PageSize);

            return new PagedResultDto<SportCenterResponseDto>(
                items.Select(i => ToDto(i)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        // ---------------- Owner ----------------

        public async Task<IEnumerable<SportCenterResponseDto>> GetByOwnerAsync(Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            return (await _sportCenterRepository.GetByOwnerAsync(ownerId)).Select(i => ToDto(i)).ToList();
        }

        public async Task<SportCenterResponseDto?> GetOwnerDetailAsync(Guid centerId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            var center = await _sportCenterRepository.GetOwnerDetailAsync(centerId, ownerId);   // includes Suspended
            return center == null ? null : await ToDetailDtoAsync(center, _ => true);
        }

        public async Task<SportCenterResponseDto> CreateAsync(Guid ownerId, CreateSportCenterDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureOwnerIsActiveAsync(ownerId);

            var (name, address) = ValidateText(request.CenterName, request.Address);

            // Owner cannot choose the status.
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

            // Suspended centers can still be edited.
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

            // Repository re-checks status and bookings.
            if (!await _sportCenterRepository.DeleteAsync(centerId, ownerId))
                throw new InvalidOperationException("The sport center can no longer be removed. Please reload and try again.");
        }

        // ---------------- Images ----------------

        public async Task AddImageAsync(Guid centerId, Guid ownerId, string imageUrl)
        {
            await EnsureOwnerIsActiveAsync(ownerId);

            if (string.IsNullOrWhiteSpace(imageUrl))
                throw new ArgumentException("Image URL cannot be empty.");

            // Image management is allowed while Suspended.
            _ = await GetOwnedCenterAsync(centerId, ownerId);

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
            _ = await GetOwnedCenterAsync(centerId, ownerId);

            if (await _sportCenterRepository.GetImageAsync(imageId, centerId) == null
                || !await _sportCenterRepository.DeleteImageAsync(imageId, centerId))
                throw new KeyNotFoundException("Image not found.");
        }

        // ---------------- Admin ----------------

        public async Task<PagedResultDto<SportCenterResponseDto>> SearchForAdminAsync(
            string? keyword, SportCenterStatus? status, PaginationParams parameters)
        {
            var (items, total) = await _sportCenterRepository.SearchForAdminAsync(
                keyword, status, parameters.PageNumber, parameters.PageSize);

            var result = new List<SportCenterResponseDto>();
            foreach (var center in items)   // page size is capped by PaginationParams
            {
                var (avg, count) = await _sportCenterRepository.GetRatingAsync(center.Id);

                // List view: no field or image detail.
                var dto = ToDto(center, avg, count, _ => false);
                dto.Images.Clear();
                result.Add(dto);
            }

            return new PagedResultDto<SportCenterResponseDto>(
                result, total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task<SportCenterResponseDto?> GetByIdForAdminAsync(Guid centerId)
        {
            var center = await _sportCenterRepository.GetByIdForAdminAsync(centerId);
            return center == null ? null : await ToDetailDtoAsync(center, f => f.Status != FieldStatus.Inactive);
        }

        // Figure 36e: Suspend sport center
        // TODO: implement SuspendAsync after IRefundService / IPaymentService are implemented.

        // Figure 36f: Reactivate sport center
        public async Task ReactivateAsync(Guid centerId)
        {
            var center = await _sportCenterRepository.GetByIdForAdminAsync(centerId)
                ?? throw new KeyNotFoundException("Sport center not found.");

            if (center.Status != SportCenterStatus.Suspended)
                throw new InvalidOperationException("Only a Suspended sport center can be reactivated.");

            if (!await _sportCenterRepository.UnsuspendAsync(centerId))
                throw new InvalidOperationException("The sport center status changed. Please reload and try again.");

            // Fields keep their own status: Maintenance stays Maintenance.
            await SafeNotifyAsync(() => _notificationService.NotifySportCenterReactivatedAsync(centerId));
        }

        // ---------------- Helpers ----------------

        private async Task<SportCenters> GetOwnedCenterAsync(Guid centerId, Guid ownerId)
        {
            return await _sportCenterRepository.GetByIdAndOwnerAsync(centerId, ownerId)
                ?? throw new KeyNotFoundException("Sport center not found or you do not own this center.");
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

        private async Task EnsureOwnerIsActiveAsync(Guid ownerId)
        {
            if (ownerId == Guid.Empty)
                throw new ArgumentException("Invalid owner ID.");

            var owner = await _userRepository.GetByIdAsync(ownerId);
            if (owner == null || owner.Status != UserStatus.Active)
                throw new UnauthorizedAccessException("Your account is not approved to manage sport centers.");
        }

        private async Task SafeNotifyAsync(Func<Task> notify)
        {
            try { await notify(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Notification failed and was skipped."); }
        }

        // ---------------- DTO mapping ----------------

        // List row (thumbnail and rating already come with the row).
        private static SportCenterResponseDto ToDto(SportCenterListItem item)
        {
            return new SportCenterResponseDto
            {
                Id = item.Center.Id,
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

        // Detail: images and fields are mapped only if the repository loaded them;
        // fieldFilter decides which fields are visible.
        private static SportCenterResponseDto ToDto(
            SportCenters c,
            double? averageRating,
            int reviewCount,
            Func<Fields, bool> fieldFilter)
        {
            return new SportCenterResponseDto
            {
                Id = c.Id,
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
                Status = f.Status?.ToString() ?? string.Empty,
                CreatedAt = f.CreatedAt
            };
        }
    }
}