using Microsoft.EntityFrameworkCore;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.Fields;
using SportManagement.DTOs.Page;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class FieldService : IFieldService
    {
        private readonly IFieldRepository _fieldRepository;
        private readonly ISportCenterRepository _sportCenterRepository;
        private readonly IUserRepository _userRepository;
        private readonly IBookingRepository _bookingRepository;
        private readonly IBookingRecoveryService _bookingRecoveryService;
        private readonly ILogger<FieldService> _logger;
        private const int MaxClosureReasonLength = 500;

        public FieldService(
            IFieldRepository fieldRepository,
            ISportCenterRepository sportCenterRepository,
            IUserRepository userRepository,
            IBookingRepository bookingRepository,
            IBookingRecoveryService bookingRecoveryService,
            ILogger<FieldService> logger)
        {
            _fieldRepository = fieldRepository;
            _sportCenterRepository = sportCenterRepository;
            _userRepository = userRepository;
            _bookingRepository = bookingRepository;
            _bookingRecoveryService = bookingRecoveryService;
            _logger = logger;
        }

        // player

        public async Task<FieldResponseDto?> GetActiveByIdAsync(Guid fieldId)
        {
            var field = await _fieldRepository.GetByIdAsync(fieldId);

            if (field == null || field.Status != FieldStatus.Active || field.SportCenter?.Status != SportCenterStatus.Active)
            {
                return null;
            }

            return ToDto(field);
        }

        public async Task<PagedResultDto<FieldResponseDto>> GetActiveAsync(PaginationParams parameters, string? fieldType = null)
        {
            var (items, total) = await _fieldRepository.GetActiveAsync(parameters.PageNumber, parameters.PageSize, fieldType);

            return new PagedResultDto<FieldResponseDto>(items.Select(f => ToDto(f)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task<PagedResultDto<FieldResponseDto>> GetActiveByCenterAsync(Guid sportCenterId, PaginationParams parameters, string? fieldType = null)
        {
            var (items, total) = await _fieldRepository.GetActiveBySportCenterIdAsync(sportCenterId, parameters.PageNumber, parameters.PageSize, fieldType);

            return new PagedResultDto<FieldResponseDto>(items.Select(f => ToDto(f)).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        // owner

        public async Task<IEnumerable<FieldResponseDto>> GetByCenterForOwnerAsync(Guid sportCenterId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);

            _ = await _sportCenterRepository.GetByIdAndOwnerAsync(sportCenterId, ownerId)
                ?? throw new KeyNotFoundException("Sport center not found or you do not own this center.");

            return (await _fieldRepository.GetByCenterAsync(sportCenterId))
                .Where(f => f.Status != FieldStatus.Inactive)
                .Select(f => ToDto(f))
                .ToList();
        }

        public async Task<FieldResponseDto?> GetOwnerFieldAsync(Guid fieldId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            var field = await _fieldRepository.GetByIdAndOwnerAsync(fieldId, ownerId);
            return field == null || field.Status == FieldStatus.Inactive ? null : ToDto(field);
        }

        public async Task<FieldResponseDto> CreateAsync(Guid ownerId, CreateFieldDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            await EnsureOwnerIsActiveAsync(ownerId);

            _ = await _sportCenterRepository.GetByIdAndOwnerAsync(request.SportCenterId, ownerId)
                ?? throw new KeyNotFoundException("Sport center not found or you do not own this center.");

            var (name, type) = ValidateFieldData(request.FieldName, request.FieldType, request.PricePerSlot);

            if (await _fieldRepository.NameExistsAsync(request.SportCenterId, name))
            {
                throw new InvalidOperationException("A field with this name already exists in the sport center.");
            }

            var entity = new Fields
            {
                Id = Guid.NewGuid(),
                SportCenterId = request.SportCenterId,
                FieldName = name,
                FieldType = type,
                PricePerSlot = request.PricePerSlot,
                Status = FieldStatus.Active,
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                await _fieldRepository.AddAsync(entity);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                throw new InvalidOperationException("A field with this name already exists in the sport center.");
            }

            return ToDto(entity);
        }

        public async Task<FieldResponseDto> UpdateAsync(Guid fieldId, Guid ownerId, UpdateFieldDto request)
        {
            ArgumentNullException.ThrowIfNull(request);

            await EnsureOwnerIsActiveAsync(ownerId);

            var field = await GetOwnedFieldAsync(fieldId, ownerId);

            var (name, type) = ValidateFieldData(request.FieldName, request.FieldType, request.PricePerSlot);

            if (await _fieldRepository.NameExistsAsync(field.SportCenterId, name, field.Id))
            {
                throw new InvalidOperationException("A field with this name already exists in the sport center.");
            }

            field.FieldName = name;
            field.FieldType = type;
            field.PricePerSlot = request.PricePerSlot;

            try
            {
                await _fieldRepository.UpdateAsync(field);
            }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                throw new InvalidOperationException("A field with this name already exists in the sport center.");
            }

            return ToDto(field);
        }

        public async Task DeleteAsync(Guid fieldId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);

            var field = await GetOwnedFieldAsync(fieldId, ownerId);

            if (await _fieldRepository.HasUpcomingConfirmedBookingsAsync(field.Id))
            {
                throw new InvalidOperationException("The field has upcoming Confirmed bookings and cannot be removed.");
            }

            await _fieldRepository.DeleteAsync(field.Id);
        }

        // Figure 22: Close Field
        public async Task<FieldClosureResultDto> CloseAsync(Guid fieldId, Guid ownerId, string reason)
        {
            await EnsureOwnerIsActiveAsync(ownerId);

            var normalizedReason = reason?.Trim() ?? string.Empty;
            if (normalizedReason.Length == 0 || normalizedReason.Length > MaxClosureReasonLength)
            {
                throw new ArgumentException(
                    $"The closure reason must contain between 1 and {MaxClosureReasonLength} characters.",
                    nameof(reason));
            }

            var field = await GetOwnedFieldAsync(fieldId, ownerId);
            if (field.Status != FieldStatus.Active)
            {
                throw new InvalidOperationException("Only an Active field can be closed.");
            }

            // RULE: The field leaves search and booking first, so no new booking lands on it while recoveries are created.
            field.Status = FieldStatus.Maintenance;
            await _fieldRepository.UpdateAsync(field);

            var now = DateTime.Now;
            // RULE: Detect Affected Bookings covers only future Confirmed bookings (Figure 5).
            // ASSUMPTION: A booking that has already started today is left as is; the closure applies from the next booking.
            var affectedBookingIds = (await _bookingRepository.GetUpcomingConfirmedWithDetailsAsync(field.Id, now))
                .Where(booking => GetBookingStartTime(booking) > now)
                .Select(booking => booking.Id)
                .ToList();

            var result = new FieldClosureResultDto { AffectedBookings = affectedBookingIds.Count };
            foreach (var bookingId in affectedBookingIds)
            {
                try
                {
                    var recovery = await _bookingRecoveryService.CreateRecoveryAsync(ownerId, new CreateBookingRecoveryDto
                    {
                        BookingId = bookingId,
                        Reason = normalizedReason
                    });

                    if (recovery.Options.Count > 0)
                        result.OptionsOffered++;
                    else
                        result.CancelledNoReplacement++;
                }
                catch (Exception ex)
                {
                    // RULE: One failing booking must not stop recovery for the other affected bookings.
                    result.Failed++;
                    _logger.LogError(ex, "Booking recovery failed for booking {BookingId} while closing field {FieldId}.", bookingId, field.Id);
                }
            }

            return result;
        }

        private static DateTime GetBookingStartTime(Bookings booking)
        {
            var startTimes = booking.BookingSlots
                .Where(slot => slot.Slot?.StartTime.HasValue == true)
                .Select(slot => slot.Slot!.StartTime!.Value)
                .ToList();

            if (!booking.BookingDate.HasValue || startTimes.Count == 0)
                return DateTime.MinValue;

            return booking.BookingDate.Value.ToDateTime(startTimes.Min());
        }

        public async Task ReactivateAsync(Guid fieldId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);

            var field = await GetOwnedFieldAsync(fieldId, ownerId);

            if (field.Status != FieldStatus.Maintenance)
            {
                throw new InvalidOperationException("Only a field in Maintenance can be reactivated.");
            }
            field.Status = FieldStatus.Active;

            await _fieldRepository.UpdateAsync(field);
        }

        private async Task<Fields> GetOwnedFieldAsync(Guid fieldId, Guid ownerId)
        {
            var field = await _fieldRepository.GetByIdAndOwnerAsync(fieldId, ownerId);

            if (field == null || field.Status == FieldStatus.Inactive)
            {
                throw new KeyNotFoundException("Field not found or you do not own this field.");
            }

            return field;
        }

        private static (string Name, string Type) ValidateFieldData(string? name, string? type, decimal price)
        {
            name = name?.Trim();
            type = type?.Trim();

            if (string.IsNullOrEmpty(name))
            {
                throw new ArgumentException("Field name is required.");
            }

            if (string.IsNullOrEmpty(type))
            {
                throw new ArgumentException("Field type is required.");
            }

            if (price <= 0)
            {
                throw new ArgumentException("Price per slot must be greater than zero.");
            }

            return (name, type);
        }

        private Task EnsureOwnerIsActiveAsync(Guid ownerId) =>
            RoleGuard.RequireActiveAsync(_userRepository, ownerId, "Owner",
                "Your account is not approved to manage fields.");

        private static FieldResponseDto ToDto(Fields f)
        {
            return new FieldResponseDto
            {
                Id = f.Id,
                SportCenterId = f.SportCenterId,
                FieldName = f.FieldName,
                FieldType = f.FieldType,
                PricePerSlot = f.PricePerSlot,
                Status = f.Status.ToString(),
                CreatedAt = f.CreatedAt
            };
        }
    }
}