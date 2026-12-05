using Microsoft.EntityFrameworkCore;
using SportManagement.Data;
using SportManagement.DTOs.AdminUnits;
using SportManagement.DTOs.BookingRecoveries.Requests;
using SportManagement.DTOs.BookingRecoveries.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    /// <summary>Implements Create Recovery Options (Figure 5): filter hard constraints, then score and rank candidates.</summary>
    // RULE: Hard constraints are the same FieldType, an Active field and sport center, and the same slots free on the same date.
    // RULE: Score = same sport center 40% + price 30% + quality (average Reviews.Rating) 30%, as stated in Figure 5.
    // TEAM-DECISION: Only fields priced at or below the original field are offered, so a recovery never needs an additional charge.
    //   PaymentService only supports redirect payments and RefundService allows one Succeeded payment per booking.
    public class RecoveryOptionService : IRecoveryOptionService
    {
        // RULE: Location score (max 40): same center (or the player's preferred center) 40, same ward 25, same province 10.
        private const decimal SameCenterWeight = 40m;
        private const decimal SameWardScore = 25m;
        private const decimal SameProvinceScore = 10m;
        private const decimal PriceWeight = 30m;
        private const decimal QualityWeight = 30m;
        private const decimal MaxRating = 5m;
        // ASSUMPTION: A sport center without reviews gets a neutral rating of 3/5 so new centers are not ranked last.
        private const decimal NeutralRating = 3m;
        private const int DefaultMaxResults = 5;
        private const int MaxAllowedResults = 10;

        private readonly AppDbContext _context;
        private readonly IFieldRepository _fieldRepository;
        private readonly IPricingService _pricingService;
        private readonly IAvailabilityService _availabilityService;
        private readonly IAdminUnitService _adminUnitService;
        private readonly ILogger<RecoveryOptionService> _logger;

        public RecoveryOptionService(
            AppDbContext context,
            IFieldRepository fieldRepository,
            IPricingService pricingService,
            IAvailabilityService availabilityService,
            IAdminUnitService adminUnitService,
            ILogger<RecoveryOptionService> logger)
        {
            _context = context;
            _fieldRepository = fieldRepository;
            _pricingService = pricingService;
            _availabilityService = availabilityService;
            _adminUnitService = adminUnitService;
            _logger = logger;
        }

        /// <inheritdoc />
        public async Task<IEnumerable<RecoveryOptionDto>> GenerateOptionsAsync(
            BookingRecoveries recovery,
            RecoverySearchCriteriaDto criteria)
        {
            ArgumentNullException.ThrowIfNull(recovery);
            ValidateId(recovery.Id, nameof(recovery));

            var booking = await LoadBookingAsync(recovery.BookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            var bookingDate = booking.BookingDate
                ?? throw new InvalidOperationException("The booking must have a date.");
            var slotIds = GetSlotIds(booking);
            var originalField = booking.Field
                ?? throw new InvalidOperationException("The booking's field could not be loaded.");

            var originalPrice = await _pricingService.CalculateFieldPriceAsync(booking.FieldId, slotIds);
            var wards = await _adminUnitService.GetWardLookupAsync();
            var origin = await LoadCenterLocationAsync(originalField.SportCenterId, wards);
            // RULE: Add-on services belong to one sport center, so a booking with services is only moved within its center.
            // Without services it may move to another center of the same province; a center without a ward stays in its center.
            var hasServices = await _context.BookingServices.AsNoTracking().AnyAsync(item => item.BookingId == booking.Id);
            var areas = hasServices || origin.WardCode == null
                ? new[] { RecoverySearchArea.SameCenter }
                : new[] { RecoverySearchArea.SameCenter, RecoverySearchArea.SameWard, RecoverySearchArea.SameProvince };

            // RULE: Search ring by ring: same center, then same ward, then same province. Inside a ring the fields are ranked
            // by score; the next ring is searched only while fewer than maxResults options were found (Figure 5).
            var maxResults = NormalizeMaxResults(criteria?.MaxResults);
            var selected = new List<(Fields Field, decimal Price, decimal Score)>();
            foreach (var area in areas)
            {
                if (selected.Count >= maxResults)
                    break;

                var candidates = await _fieldRepository.GetRecoveryCandidatesAsync(
                    originalField.FieldType,
                    bookingDate,
                    slotIds,
                    booking.FieldId,
                    DateTime.UtcNow,
                    area,
                    originalField.SportCenterId,
                    origin.WardCode,
                    origin.ProvinceCode);
                if (candidates.Count == 0)
                    continue;

                var ratings = await LoadAverageRatingsAsync(candidates.Select(field => field.SportCenterId));
                var scored = new List<(Fields Field, decimal Price, decimal Score)>();
                foreach (var candidate in candidates)
                {
                    if (criteria?.PreferredSportCenterId is Guid preferredCenterId && candidate.SportCenterId != preferredCenterId)
                        continue;

                    decimal price;
                    try
                    {
                        price = await _pricingService.CalculateFieldPriceAsync(candidate.Id, slotIds);
                    }
                    catch (InvalidOperationException exception)
                    {
                        _logger.LogWarning(exception, "Recovery candidate field {FieldId} was skipped because its price is invalid.", candidate.Id);
                        continue;
                    }

                    if (price > originalPrice)
                        continue;
                    if (criteria?.MaxPrice is decimal maxPrice && price > maxPrice)
                        continue;

                    ratings.TryGetValue(candidate.SportCenterId, out var averageRating);
                    var score = CalculateScore(
                        origin,
                        criteria?.PreferredSportCenterId,
                        ToLocation(candidate.SportCenterId, candidate.SportCenter?.WardCode, wards),
                        originalPrice,
                        price,
                        averageRating);
                    scored.Add((candidate, price, score));
                }

                selected.AddRange(scored
                    .OrderByDescending(item => item.Score)
                    .ThenBy(item => item.Price)
                    .ThenBy(item => item.Field.FieldName)
                    .Take(maxResults - selected.Count));
            }

            // RULE: Regenerating replaces earlier offers; old Available options can no longer be selected.
            var previousOptions = await _context.RecoveryOptions
                .Where(option => option.RecoveryId == recovery.Id && option.Status == RecoveryOptionStatus.Available)
                .ToListAsync();
            foreach (var previous in previousOptions)
                previous.Status = RecoveryOptionStatus.Unavailable;

            var now = DateTime.UtcNow;
            var options = selected.Select(item => new RecoveryOptions
            {
                RecoveryId = recovery.Id,
                FieldId = item.Field.Id,
                BookingDate = bookingDate,
                Price = item.Price,
                PriceDifference = RoundMoney(item.Price - originalPrice),
                Score = ToStoredScore(item.Score),
                Status = RecoveryOptionStatus.Available,
                CreatedAt = now,
                RecoveryOptionSlots = slotIds
                    .Select(slotId => new RecoveryOptionSlots { SlotId = slotId })
                    .ToList()
            }).ToList();

            await _context.RecoveryOptions.AddRangeAsync(options);
            await _context.SaveChangesAsync();

            return options
                .Select((option, index) => ToDto(option, selected[index].Field, wards))
                .ToList();
        }

        /// <inheritdoc />
        public async Task<IEnumerable<RecoveryOptionDto>> SearchAsync(
            Guid recoveryId,
            RecoverySearchCriteriaDto criteria)
        {
            ValidateId(recoveryId, nameof(recoveryId));

            var query = OptionQuery()
                .Where(option => option.RecoveryId == recoveryId && option.Status == RecoveryOptionStatus.Available);
            if (criteria?.MaxPrice is decimal maxPrice)
                query = query.Where(option => option.Price <= maxPrice);
            if (criteria?.PreferredSportCenterId is Guid preferredCenterId)
                query = query.Where(option => option.Field!.SportCenterId == preferredCenterId);

            var wards = await _adminUnitService.GetWardLookupAsync();
            // RULE: Offers are listed ring by ring (same center, same ward, same province), then by score, as they were generated.
            var originCenterId = await _context.BookingRecoveries
                .AsNoTracking()
                .Where(item => item.Id == recoveryId)
                .Select(item => (Guid?)item.Booking!.Field!.SportCenterId)
                .FirstOrDefaultAsync();
            var origin = originCenterId is Guid centerId ? await LoadCenterLocationAsync(centerId, wards) : null;
            var options = (await query.ToListAsync())
                .OrderBy(option => origin == null || option.Field?.SportCenter == null
                    ? 0
                    : (int)AreaOf(origin, ToLocation(option.Field.SportCenterId, option.Field.SportCenter.WardCode, wards)))
                .ThenByDescending(option => option.Score)
                .ThenBy(option => option.Price)
                .ToList();

            var maxResults = NormalizeMaxResults(criteria?.MaxResults);
            var result = new List<RecoveryOptionDto>();
            foreach (var option in options)
            {
                if (result.Count >= maxResults)
                    break;
                // RULE: Options whose slots were taken after generation are hidden instead of being offered.
                if (!await AreOptionSlotsAvailableAsync(option))
                    continue;
                result.Add(ToDto(option, option.Field, wards));
            }

            return result;
        }

        /// <inheritdoc />
        public async Task<RecoveryOptionDto?> GetByIdAsync(Guid recoveryId, Guid optionId)
        {
            ValidateId(recoveryId, nameof(recoveryId));
            ValidateId(optionId, nameof(optionId));

            var option = await OptionQuery()
                .FirstOrDefaultAsync(item => item.Id == optionId && item.RecoveryId == recoveryId);
            return option == null ? null : ToDto(option, option.Field, await _adminUnitService.GetWardLookupAsync());
        }

        /// <inheritdoc />
        public async Task<bool> BelongsToRecoveryAsync(Guid recoveryId, Guid optionId)
        {
            ValidateId(recoveryId, nameof(recoveryId));
            ValidateId(optionId, nameof(optionId));

            return await _context.RecoveryOptions
                .AsNoTracking()
                .AnyAsync(option => option.Id == optionId && option.RecoveryId == recoveryId);
        }

        /// <inheritdoc />
        public async Task<bool> IsSelectableAsync(Guid recoveryId, Guid optionId)
        {
            ValidateId(recoveryId, nameof(recoveryId));
            ValidateId(optionId, nameof(optionId));

            var option = await _context.RecoveryOptions
                .AsNoTracking()
                .Include(item => item.Recovery)
                .Include(item => item.RecoveryOptionSlots)
                .FirstOrDefaultAsync(item => item.Id == optionId && item.RecoveryId == recoveryId);
            if (option?.Recovery == null)
                return false;

            if (option.Status != RecoveryOptionStatus.Available)
                return false;
            if (option.Recovery.Status != BookingRecoveryStatus.OptionsAvailable)
                return false;
            if (option.Recovery.ExpiresAt.HasValue && option.Recovery.ExpiresAt.Value <= DateTime.Now)
                return false;

            return await AreOptionSlotsAvailableAsync(option);
        }

        /// <inheritdoc />
        public async Task<decimal> CalculateScoreAsync(Guid optionId, RecoverySearchCriteriaDto criteria)
        {
            ValidateId(optionId, nameof(optionId));

            var option = await _context.RecoveryOptions
                .AsNoTracking()
                .Include(item => item.Field)
                    .ThenInclude(field => field!.SportCenter)
                .Include(item => item.Recovery)
                .FirstOrDefaultAsync(item => item.Id == optionId)
                ?? throw new KeyNotFoundException("Recovery option not found.");
            var replacementField = option.Field
                ?? throw new InvalidOperationException("The option's field could not be loaded.");
            var booking = await LoadBookingAsync(option.Recovery!.BookingId)
                ?? throw new KeyNotFoundException("Booking not found.");
            var slotIds = GetSlotIds(booking);

            var originalField = booking.Field
                ?? throw new InvalidOperationException("The booking's field could not be loaded.");

            // ASSUMPTION: The score is measured against the booking's current field, which is the original field while
            // the offer is open. After a swap the booking already points to the selected field, so the stored Score is the reference.
            var originalPrice = await _pricingService.CalculateFieldPriceAsync(booking.FieldId, slotIds);
            var replacementPrice = await _pricingService.CalculateFieldPriceAsync(option.FieldId, slotIds);
            var ratings = await LoadAverageRatingsAsync(new[] { replacementField.SportCenterId });
            ratings.TryGetValue(replacementField.SportCenterId, out var averageRating);

            var wards = await _adminUnitService.GetWardLookupAsync();
            return CalculateScore(
                await LoadCenterLocationAsync(originalField.SportCenterId, wards),
                criteria?.PreferredSportCenterId,
                ToLocation(replacementField.SportCenterId, replacementField.SportCenter?.WardCode, wards),
                originalPrice,
                replacementPrice,
                averageRating);
        }

        /// <inheritdoc />
        public async Task ExpireOptionsAsync(Guid recoveryId, DateTime currentTime)
        {
            ValidateId(recoveryId, nameof(recoveryId));

            var recovery = await _context.BookingRecoveries
                .Include(item => item.RecoveryOptions)
                .FirstOrDefaultAsync(item => item.Id == recoveryId)
                ?? throw new KeyNotFoundException("Recovery not found.");

            var isActive = recovery.Status == BookingRecoveryStatus.Pending
                || recovery.Status == BookingRecoveryStatus.OptionsAvailable;
            var deadlinePassed = recovery.ExpiresAt.HasValue && recovery.ExpiresAt.Value <= currentTime;
            if (isActive && !deadlinePassed)
                return;

            var changed = false;
            foreach (var option in recovery.RecoveryOptions.Where(item => item.Status == RecoveryOptionStatus.Available))
            {
                option.Status = RecoveryOptionStatus.Expired;
                changed = true;
            }

            if (changed)
                await _context.SaveChangesAsync();
        }

        private async Task<bool> AreOptionSlotsAvailableAsync(RecoveryOptions option)
        {
            if (!option.BookingDate.HasValue)
                return false;

            var slotIds = option.RecoveryOptionSlots.Select(slot => slot.SlotId).Distinct().ToList();
            if (slotIds.Count == 0)
                return false;

            return await _availabilityService.AreSlotsAvailableAsync(
                option.FieldId,
                option.BookingDate.Value.ToDateTime(TimeOnly.MinValue),
                slotIds);
        }

        private async Task<Bookings?> LoadBookingAsync(Guid bookingId)
        {
            return await _context.Bookings
                .AsNoTracking()
                .Include(booking => booking.Field)
                .Include(booking => booking.BookingSlots)
                .FirstOrDefaultAsync(booking => booking.Id == bookingId);
        }

        private async Task<Dictionary<Guid, decimal>> LoadAverageRatingsAsync(IEnumerable<Guid> sportCenterIds)
        {
            var ids = sportCenterIds.Distinct().ToList();
            if (ids.Count == 0)
                return new Dictionary<Guid, decimal>();

            var averages = await _context.Reviews
                .AsNoTracking()
                .Where(review => ids.Contains(review.SportCenterId))
                .GroupBy(review => review.SportCenterId)
                .Select(group => new { SportCenterId = group.Key, Average = group.Average(review => (double)review.Rating) })
                .ToListAsync();

            return averages.ToDictionary(item => item.SportCenterId, item => (decimal)item.Average);
        }

        private async Task<CenterLocation> LoadCenterLocationAsync(Guid sportCenterId, IReadOnlyDictionary<string, WardLocation> wards)
        {
            var wardCode = await _context.SportCenters
                .AsNoTracking()
                .Where(center => center.Id == sportCenterId)
                .Select(center => center.WardCode)
                .FirstOrDefaultAsync();
            return ToLocation(sportCenterId, wardCode, wards);
        }

        private static CenterLocation ToLocation(Guid sportCenterId, string? wardCode, IReadOnlyDictionary<string, WardLocation> wards) =>
            wardCode != null && wards.TryGetValue(wardCode, out var ward)
                ? new CenterLocation(sportCenterId, ward.WardCode, ward.ProvinceCode)
                : new CenterLocation(sportCenterId, null, null);

        private sealed record CenterLocation(Guid SportCenterId, string? WardCode, string? ProvinceCode);

        private static RecoverySearchArea AreaOf(CenterLocation origin, CenterLocation candidate)
        {
            if (candidate.SportCenterId == origin.SportCenterId)
                return RecoverySearchArea.SameCenter;
            return origin.WardCode != null && candidate.WardCode == origin.WardCode
                ? RecoverySearchArea.SameWard
                : RecoverySearchArea.SameProvince;
        }

        private static decimal LocationScore(CenterLocation origin, Guid? preferredSportCenterId, CenterLocation candidate)
        {
            // ASSUMPTION: A sport center the player prefers counts the same as staying at the original sport center.
            if (candidate.SportCenterId == origin.SportCenterId || candidate.SportCenterId == preferredSportCenterId)
                return SameCenterWeight;
            if (origin.WardCode != null && candidate.WardCode == origin.WardCode)
                return SameWardScore;
            if (origin.ProvinceCode != null && candidate.ProvinceCode == origin.ProvinceCode)
                return SameProvinceScore;
            return 0m;
        }

        private IQueryable<RecoveryOptions> OptionQuery()
        {
            return _context.RecoveryOptions
                .AsNoTracking()
                .Include(option => option.Field)
                    .ThenInclude(field => field!.SportCenter)
                .Include(option => option.RecoveryOptionSlots);
        }

        private static decimal CalculateScore(
            CenterLocation origin,
            Guid? preferredSportCenterId,
            CenterLocation candidate,
            decimal originalPrice,
            decimal candidatePrice,
            decimal averageRating)
        {
            var locationScore = LocationScore(origin, preferredSportCenterId, candidate);

            // ASSUMPTION: The closer the price is to the original, the more similar the field; equal price scores the full 30.
            var priceScore = originalPrice <= 0m
                ? PriceWeight
                : PriceWeight * (1m - Math.Min(1m, Math.Abs(candidatePrice - originalPrice) / originalPrice));

            var rating = averageRating > 0m ? Math.Clamp(averageRating, 0m, MaxRating) : NeutralRating;
            var qualityScore = QualityWeight * rating / MaxRating;

            return Math.Round(locationScore + priceScore + qualityScore, 2, MidpointRounding.AwayFromZero);
        }

        private static RecoveryOptionDto ToDto(RecoveryOptions option, Fields? field, IReadOnlyDictionary<string, WardLocation> wards)
        {
            var center = field?.SportCenter;
            WardLocation? ward = null;
            if (center?.WardCode != null)
                wards.TryGetValue(center.WardCode, out ward);
            return new RecoveryOptionDto
            {
                OptionId = option.Id,
                FieldId = option.FieldId,
                FieldName = field?.FieldName ?? string.Empty,
                SportCenterId = field?.SportCenterId ?? Guid.Empty,
                SportCenterName = field?.SportCenter?.CenterName ?? string.Empty,
                SportCenterAddress = center == null
                    ? string.Empty
                    : string.Join(", ", new[] { center.Address, ward?.WardName, ward?.ProvinceName }.Where(part => !string.IsNullOrWhiteSpace(part))),
                BookingDate = option.BookingDate ?? default,
                TimeSlotIds = option.RecoveryOptionSlots.Select(slot => slot.SlotId).ToList(),
                Price = option.Price,
                PriceDifference = option.PriceDifference,
                Score = option.Score
            };
        }

        private static List<Guid> GetSlotIds(Bookings booking)
        {
            var slotIds = booking.BookingSlots.Select(slot => slot.SlotId).Distinct().ToList();
            if (slotIds.Count == 0)
                throw new InvalidOperationException("The booking has no slots to recover.");
            return slotIds;
        }

        private static int NormalizeMaxResults(int? maxResults)
        {
            if (!maxResults.HasValue || maxResults.Value <= 0)
                return DefaultMaxResults;
            return Math.Min(maxResults.Value, MaxAllowedResults);
        }

        private static int ToStoredScore(decimal score)
        {
            return (int)Math.Round(score, MidpointRounding.AwayFromZero);
        }

        private static decimal RoundMoney(decimal amount)
        {
            return Math.Round(amount, 2, MidpointRounding.AwayFromZero);
        }

        private static void ValidateId(Guid id, string parameterName)
        {
            if (id == Guid.Empty)
                throw new ArgumentException("The identifier must not be empty.", parameterName);
        }
    }
}
