using SportManagement.DTOs.Availability.Responses;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;

namespace SportManagement.Services.Implements
{
    public class TimeSlotService : ITimeSlotService
    {
        private readonly ITimeSlotRepository _timeSlotRepository;

        public TimeSlotService(ITimeSlotRepository timeSlotRepository)
        {
            _timeSlotRepository = timeSlotRepository;
        }

        public async Task<AvailableSlotDto?> GetByIdAsync(Guid slotId)
        {
            var slot = await _timeSlotRepository.GetByIdAsync(slotId);
            return slot == null || !HasTimes(slot) ? null : ToDto(slot);
        }

        public async Task<IEnumerable<AvailableSlotDto>> GetAllAsync()
        {
            return (await _timeSlotRepository.GetAllAsync())
                .Where(HasTimes)
                .Select(ToDto)
                .ToList();
        }

        public async Task<IEnumerable<AvailableSlotDto>> GetByTimeRangeAsync(TimeOnly startTime, TimeOnly endTime)
        {
            if (startTime >= endTime)
                throw new ArgumentException("Start time must be earlier than end time.");

            return (await _timeSlotRepository.GetAllAsync())
                .Where(HasTimes)
                .Where(s => s.StartTime!.Value >= startTime && s.EndTime!.Value <= endTime)
                .Select(ToDto)
                .ToList();
        }

        public async Task ValidateSlotIdsAsync(IEnumerable<Guid> slotIds)
        {
            await ResolveSlotsAsync(slotIds);
        }

        public async Task<bool> IsContinuousAsync(IEnumerable<Guid> slotIds)
        {
            var slots = (await ResolveSlotsAsync(slotIds))
                .OrderBy(s => s.StartTime)
                .ToList();

            for (var i = 1; i < slots.Count; i++)
            {
                if (slots[i].StartTime != slots[i - 1].EndTime)
                    return false;
            }
            return true;
        }

        public async Task<bool> IsValidBookingTimeAsync(IEnumerable<Guid> slotIds, DateOnly bookingDate)
        {
            var slots = await ResolveSlotsAsync(slotIds);

            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);

            if (bookingDate < today) return false;
            if (bookingDate > today) return true;

            var nowTime = TimeOnly.FromDateTime(now);
            return slots.All(s => s.StartTime!.Value > nowTime);
        }

        private async Task<List<TimeSlots>> ResolveSlotsAsync(IEnumerable<Guid> slotIds)
        {
            var ids = slotIds?.ToList();
            if (ids == null || ids.Count == 0)
                throw new ArgumentException("At least one time slot is required.");
            if (ids.Any(id => id == Guid.Empty))
                throw new ArgumentException("Invalid time slot ID.");
            if (ids.Distinct().Count() != ids.Count)
                throw new ArgumentException("Duplicate time slots are not allowed.");

            var all = (await _timeSlotRepository.GetAllAsync()).ToDictionary(s => s.Id);

            var result = new List<TimeSlots>(ids.Count);
            foreach (var id in ids)
            {
                if (!all.TryGetValue(id, out var slot) || !HasTimes(slot))
                    throw new KeyNotFoundException($"Time slot '{id}' was not found.");
                result.Add(slot);
            }
            return result;
        }

        private static bool HasTimes(TimeSlots s) => s.StartTime.HasValue && s.EndTime.HasValue;

        private static AvailableSlotDto ToDto(TimeSlots s) => new()
        {
            SlotId = s.Id,
            StartTime = s.StartTime,
            EndTime = s.EndTime,
            IsAvailable = true
        };
    }
}