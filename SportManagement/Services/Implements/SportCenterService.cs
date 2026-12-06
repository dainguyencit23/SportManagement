using SportManagement.DTOs.AdminUnits;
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
        private readonly IAdminUnitService _adminUnitService;
        private readonly IFileStorage _fileStorage;
        private readonly ILogger<SportCenterService> _logger;

        public SportCenterService(ISportCenterRepository sportCenterRepository, IUserRepository userRepository, INotificationService notificationService, IRefundService refundService, IAdminUnitService adminUnitService, IFileStorage fileStorage, ILogger<SportCenterService> logger)
        {
            _sportCenterRepository = sportCenterRepository;
            _userRepository = userRepository;
            _notificationService = notificationService;
            _refundService = refundService;
            _adminUnitService = adminUnitService;
            _fileStorage = fileStorage;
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
            var wards = await _adminUnitService.GetWardLookupAsync();
            return new PagedResultDto<SportCenterResponseDto>(items.Select(i => ToDto(i, wards)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task<IEnumerable<SportCenterResponseDto>> GetByOwnerAsync(Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            var wards = await _adminUnitService.GetWardLookupAsync();
            return (await _sportCenterRepository.GetByOwnerAsync(ownerId)).Select(i => ToDto(i, wards)).ToList();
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
            var ward = await RequireWardAsync(request.WardCode);
            var entity = new SportCenters
            {
                Id = Guid.NewGuid(),
                OwnerId = ownerId,
                CenterName = name,
                Address = address,
                WardCode = ward.WardCode,
                Description = request.Description?.Trim(),
                Status = SportCenterStatus.Active,
                CreatedAt = DateTime.UtcNow
            };
            await _sportCenterRepository.AddAsync(entity);
            return ToDto(entity, ward, null, 0, _ => true);
        }

        public async Task<SportCenterResponseDto> UpdateAsync(Guid centerId, Guid ownerId, UpdateSportCenterDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureOwnerIsActiveAsync(ownerId);
            var center = await GetOwnedCenterAsync(centerId, ownerId);
            var (name, address) = ValidateText(request.CenterName, request.Address);
            var ward = await RequireWardAsync(request.WardCode);
            center.CenterName = name;
            center.Address = address;
            center.WardCode = ward.WardCode;
            center.Description = request.Description?.Trim();
            await _sportCenterRepository.UpdateAsync(center);
            return await ToDetailDtoAsync(center, _ => true);
        }

        public async Task DeleteAsync(Guid centerId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            var center = await GetOwnedCenterAsync(centerId, ownerId);
            if (center.Status == SportCenterStatus.Suspended) throw new InvalidOperationException("A suspended sport center cannot be removed.");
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

        public async Task<IReadOnlyList<SportCenterImageDto>> UploadImagesAsync(Guid centerId, Guid ownerId, IReadOnlyCollection<IFormFile> files)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            await GetOwnedCenterAsync(centerId, ownerId);

            // Validate every file before writing any, so a bad file in the batch stores nothing.
            var validated = await ImageFileRules.ValidateManyAsync(files);
            var saved = new List<SportCenterImages>(validated.Count);
            try
            {
                foreach (var image in validated)
                {
                    var url = await _fileStorage.SaveAsync(image.Content, ImageFolder(centerId), image.Extension);
                    saved.Add(new SportCenterImages { Id = Guid.NewGuid(), SportCenterId = centerId, ImageUrl = url });
                }
                await _sportCenterRepository.AddImagesAsync(saved);
            }
            catch
            {
                foreach (var image in saved)
                    await _fileStorage.DeleteAsync(image.ImageUrl);
                throw;
            }
            finally
            {
                foreach (var image in validated)
                    await image.Content.DisposeAsync();
            }

            return saved.Select(i => new SportCenterImageDto { Id = i.Id, ImageUrl = i.ImageUrl }).ToList();
        }

        public async Task<SportCenterImageDto> ReplaceImageAsync(Guid centerId, Guid ownerId, Guid imageId, IFormFile file)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            await GetOwnedCenterAsync(centerId, ownerId);
            var image = await _sportCenterRepository.GetImageAsync(imageId, centerId) ?? throw new KeyNotFoundException("Image not found.");

            var validated = await ImageFileRules.ValidateAsync(file);
            string newUrl;
            await using (validated.Content)
            {
                newUrl = await _fileStorage.SaveAsync(validated.Content, ImageFolder(centerId), validated.Extension);
            }

            var oldUrl = image.ImageUrl;
            image.ImageUrl = newUrl;
            try
            {
                await _sportCenterRepository.UpdateImageAsync(image);
            }
            catch
            {
                await _fileStorage.DeleteAsync(newUrl);
                throw;
            }

            // The old file is removed only after the database points at the new one.
            await _fileStorage.DeleteAsync(oldUrl);
            return new SportCenterImageDto { Id = image.Id, ImageUrl = image.ImageUrl };
        }

        public async Task RemoveImageAsync(Guid centerId, Guid ownerId, Guid imageId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            await GetOwnedCenterAsync(centerId, ownerId);
            var image = await _sportCenterRepository.GetImageAsync(imageId, centerId);
            if (image == null || !await _sportCenterRepository.DeleteImageAsync(imageId, centerId))
                throw new KeyNotFoundException("Image not found.");
            await _fileStorage.DeleteAsync(image.ImageUrl);
        }

        private static string ImageFolder(Guid centerId) => $"sport-centers/{centerId:N}";

        public async Task<PagedResultDto<SportCenterResponseDto>> SearchForAdminAsync(string? keyword, SportCenterStatus? status, PaginationParams parameters)
        {
            var (items, total) = await _sportCenterRepository.SearchForAdminAsync(keyword, status, parameters.PageNumber, parameters.PageSize);
            var result = new List<SportCenterResponseDto>();
            var list = items.ToList();
            var ratings = await _sportCenterRepository.GetRatingsAsync(list.Select(c => c.Id));
            var wards = await _adminUnitService.GetWardLookupAsync();
            foreach (var center in list)
            {
                ratings.TryGetValue(center.Id, out var r);          // trung tâm chưa có review: (null, 0)
                var dto = ToDto(center, Lookup(wards, center.WardCode), r.Average, r.Count, _ => false);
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

        public async Task<IReadOnlyList<Guid>?> SuspendAsync(Guid centerId, Guid adminId, string reason)
        {
            if (centerId == Guid.Empty)
                throw new ArgumentException("Sport center ID must not be empty.", nameof(centerId));
            if (adminId == Guid.Empty)
                throw new ArgumentException("Admin ID must not be empty.", nameof(adminId));
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 450)
                throw new ArgumentException("The suspension reason must contain between 1 and 450 characters.", nameof(reason));

            await RoleGuard.RequireActiveAsync(_userRepository, adminId, "Admin", "Only an active administrator can change a sport center's status.");
            var center = await _sportCenterRepository.GetByIdForAdminAsync(centerId) ?? throw new KeyNotFoundException("Sport center not found.");
            if (center.Status != SportCenterStatus.Active)
                throw new InvalidOperationException("Only an Active sport center can be suspended.");
            var cancellationReason = reason.Trim();
            var cancelledBookingIds = await _sportCenterRepository.SuspendAsync(centerId, cancellationReason);
            if (cancelledBookingIds == null)
                return null;

            // Keep each booking's refund amount so the player's notification states it (Figure 36).
            var refundAmounts = new Dictionary<Guid, decimal>();
            foreach (var bookingId in cancelledBookingIds)
            {
                var refundAmount = await RefundSuspendedBookingAsync(bookingId, cancellationReason);
                if (refundAmount.HasValue)
                    refundAmounts[bookingId] = refundAmount.Value;
            }
            await SafeNotifyAsync(() => _notificationService.NotifySportCenterSuspendedAsync(centerId));
            if (cancelledBookingIds.Count > 0)
                await SafeNotifyAsync(() => _notificationService.NotifyBookingsCancelledBySuspensionAsync(cancelledBookingIds, refundAmounts));
            return cancelledBookingIds;
        }

        // Returns the amount owed to the player (0 = nothing paid, null = unknown). The amount is returned even when the
        // refund request fails, because Admin still has to refund it.
        private async Task<decimal?> RefundSuspendedBookingAsync(Guid bookingId, string reason)
        {
            decimal? netPaid = null;
            try
            {
                netPaid = Math.Max(await _refundService.GetNetPaidAsync(bookingId), 0m);
                if (netPaid <= 0m) return 0m;
                await _refundService.CreateAsync(null, new CreateRefundRequestDto
                {
                    BookingId = bookingId,
                    InitiatorType = RefundInitiatorType.CourtClosure,
                    Reason = reason
                });
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "The suspension refund for booking {BookingId} failed and requires Admin handling.", bookingId);
            }
            return netPaid;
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
            return ToDto(center, await _adminUnitService.FindWardAsync(center.WardCode), avg, count, fieldFilter);
        }

        // RULE: The client sends only the ward code; the province is derived from it so the two can never disagree.
        private async Task<WardLocation> RequireWardAsync(string? wardCode)
        {
            if (string.IsNullOrWhiteSpace(wardCode))
                throw new ArgumentException("Ward is required. Choose the province, then the ward of the sport center.");
            return await _adminUnitService.FindWardAsync(wardCode) ?? throw new ArgumentException("Ward not found. Choose a ward from the list of the selected province.");
        }

        private static WardLocation? Lookup(IReadOnlyDictionary<string, WardLocation> wards, string? wardCode) => wardCode != null && wards.TryGetValue(wardCode, out var ward) ? ward : null;

        private static string FullAddress(string address, WardLocation? ward) => ward == null ? address : string.Join(", ", new[] { address, ward.WardName, ward.ProvinceName }.Where(s => !string.IsNullOrWhiteSpace(s)));

        private static void ApplyLocation(SportCenterResponseDto dto, WardLocation? ward)
        {
            dto.WardCode = ward?.WardCode;
            dto.WardName = ward?.WardName;
            dto.ProvinceCode = ward?.ProvinceCode;
            dto.ProvinceName = ward?.ProvinceName;
            dto.FullAddress = FullAddress(dto.Address, ward);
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

        private Task EnsureOwnerIsActiveAsync(Guid ownerId) => RoleGuard.RequireActiveAsync(_userRepository, ownerId, "Owner", "Your account is not approved to manage sport centers.");

        private async Task SafeNotifyAsync(Func<Task> notify)
        {
            try { await notify(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Notification failed."); }
        }

        private static SportCenterResponseDto ToDto(SportCenterListItem item, IReadOnlyDictionary<string, WardLocation> wards)
        {
            var dto = new SportCenterResponseDto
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
            ApplyLocation(dto, Lookup(wards, item.Center.WardCode));
            return dto;
        }

        private static SportCenterResponseDto ToDto(SportCenters c, WardLocation? ward, double? averageRating, int reviewCount, Func<Fields, bool> fieldFilter)
        {
            var dto = new SportCenterResponseDto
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
                Images = c.Images.Select(i => new SportCenterImageDto { Id = i.Id, ImageUrl = i.ImageUrl }).ToList(),
                Fields = c.Fields
                    .Where(fieldFilter)
                    .OrderBy(f => f.FieldName)
                    .Select(f => ToDto(f))
                    .ToList()
            };
            ApplyLocation(dto, ward);
            return dto;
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