using Microsoft.EntityFrameworkCore;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Services;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
// "Services" alone resolves to the SportManagement.Services namespace here, so the entity needs an alias.
using ServiceEntity = SportManagement.Models.Services;

namespace SportManagement.Services.Implements
{
    public class ServiceCatalogService : IServiceService
    {
        private const string AdminRole = "Admin";
        private const int MaxNameLength = 150;      // Services.ServiceName nvarchar(150)
        private const int MaxTypeLength = 50;       // Services.Type nvarchar(50)
        private const decimal MaxPrice = 9_999_999_999_999.99m;   // decimal(15,2)
        private readonly IServiceRepository _serviceRepository;
        private readonly IUserRepository _userRepository;
        private readonly ILogger<ServiceCatalogService> _logger;

        public ServiceCatalogService(
            IServiceRepository serviceRepository,
            IUserRepository userRepository,
            ILogger<ServiceCatalogService> logger)
        {
            _serviceRepository = serviceRepository;
            _userRepository = userRepository;
            _logger = logger;
        }

        // ---------------- View ----------------

        public async Task<ServiceResponseDto?> GetByIdAsync(Guid serviceId)
        {
            var service = await _serviceRepository.GetByIdAsync(serviceId);
            return service == null ? null : ToDto(service);
        }

        public async Task<PagedResultDto<ServiceResponseDto>> GetActiveAsync(PaginationParams parameters)
        {
            var (items, total) = await _serviceRepository.GetActiveAsync(parameters.PageNumber, parameters.PageSize);

            return new PagedResultDto<ServiceResponseDto>(
                items.Select(s => ToDto(s)).ToList(),
                total,
                parameters.PageNumber,
                parameters.PageSize);
        }

        public async Task<IEnumerable<ServiceResponseDto>> GetListAsync(ServiceStatus? status, string? keyword)
        {
            return (await _serviceRepository.GetListAsync(status, keyword))
                .Select(s => ToDto(s))
                .ToList();
        }

        public Task<bool> IsUsedByBookingAsync(Guid serviceId)
        {
            return _serviceRepository.IsUsedByBookingAsync(serviceId);
        }

        // ---------------- Admin: Add / Edit ----------------

        public async Task<ServiceResponseDto> CreateAsync(Guid adminId, CreateServiceDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureAdminAsync(adminId);

            var (name, price, type, description) = ValidateData(request.ServiceName, request.Price, request.Type, request.Description);
            EnsureStatusIsValid(request.Status);

            if (await _serviceRepository.NameExistsAsync(name))
                throw new InvalidOperationException("A service with this name already exists.");

            var entity = new ServiceEntity
            {
                Id = Guid.NewGuid(),
                ServiceName = name,
                Price = price,
                Type = type,
                Description = description,
                Status = request.Status,
                CreatedAt = DateTime.UtcNow
            };

            try
            {
                await _serviceRepository.AddAsync(entity);
            }
            catch (DbUpdateException)
            {
                // The database also has a unique index on ServiceName: two admins saving the same name at once.
                if (await _serviceRepository.NameExistsAsync(name))
                    throw new InvalidOperationException("A service with this name already exists.");
                throw;
            }

            return ToDto(entity);
        }

        public async Task<ServiceResponseDto> UpdateAsync(Guid serviceId, Guid adminId, UpdateServiceDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureAdminAsync(adminId);

            var service = await GetExistingAsync(serviceId);

            var (name, price, type, description) = ValidateData(
                request.ServiceName, request.Price, request.Type, request.Description);

            if (await _serviceRepository.NameExistsAsync(name, service.Id))
                throw new InvalidOperationException("A service with this name already exists.");

            // Status is not changed here: use SetStatusAsync / ActivateAsync / DeactivateAsync.
            // Bookings keep the price copied at booking time (BookingServices.Price), so a new price only affects new bookings.
            service.ServiceName = name;
            service.Price = price;
            service.Type = type;
            service.Description = description;

            try
            {
                await _serviceRepository.UpdateAsync(service);
            }
            catch (DbUpdateException)
            {
                if (await _serviceRepository.NameExistsAsync(name, service.Id))
                    throw new InvalidOperationException("A service with this name already exists.");
                throw;
            }

            return ToDto(service);
        }

        // ---------------- Admin: status ----------------

        public async Task<ServiceResponseDto> SetStatusAsync(Guid serviceId, Guid adminId, ServiceStatus status)
        {
            await EnsureAdminAsync(adminId);
            EnsureStatusIsValid(status);

            var service = await GetExistingAsync(serviceId);

            if (service.Status != status)
            {
                service.Status = status;
                await _serviceRepository.UpdateAsync(service);
            }

            return ToDto(service);
        }

        public Task ActivateAsync(Guid serviceId, Guid adminId)
            => SetStatusAsync(serviceId, adminId, ServiceStatus.Active);

        public Task DeactivateAsync(Guid serviceId, Guid adminId)
            => SetStatusAsync(serviceId, adminId, ServiceStatus.Inactive);

        // ---------------- Admin: Remove ----------------

        // Figure 34: if the service is used by a booking (BookingServices) it is set to Inactive, otherwise it is deleted.
        public async Task<ServiceRemovalResult> DeleteAsync(Guid serviceId, Guid adminId)
        {
            await EnsureAdminAsync(adminId);
            var service = await GetExistingAsync(serviceId);

            if (await _serviceRepository.IsUsedByBookingAsync(service.Id))
            {
                await DeactivateEntityAsync(service);
                return ServiceRemovalResult.Deactivated;
            }

            try
            {
                await _serviceRepository.DeleteAsync(service.Id);
                return ServiceRemovalResult.Deleted;
            }
            catch (DbUpdateException ex)
            {
                // A booking started using the service between the check and the delete (foreign key refused it).
                _logger.LogWarning(ex, "Service {ServiceId} became used while being deleted; deactivating it instead.", service.Id);
                await DeactivateEntityAsync(service);
                return ServiceRemovalResult.Deactivated;
            }
        }

        // ---------------- Helpers ----------------

        private async Task DeactivateEntityAsync(ServiceEntity service)
        {
            if (service.Status == ServiceStatus.Inactive) return;
            service.Status = ServiceStatus.Inactive;
            await _serviceRepository.UpdateAsync(service);
        }

        private async Task<ServiceEntity> GetExistingAsync(Guid serviceId)
        {
            return await _serviceRepository.GetByIdAsync(serviceId)
                ?? throw new KeyNotFoundException("Service not found.");
        }

        private static (string Name, decimal Price, string? Type, string? Description) ValidateData(
            string? name, decimal price, string? type, string? description)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("Service name is required.");
            if (name.Length > MaxNameLength)
                throw new ArgumentException($"Service name must be at most {MaxNameLength} characters.");

            // Figure 34: the price must be at least 0.
            if (price < 0)
                throw new ArgumentException("Price must be at least 0.");
            if (price > MaxPrice)
                throw new ArgumentException("Price is too large.");

            type = string.IsNullOrWhiteSpace(type) ? null : type.Trim();
            if (type != null && type.Length > MaxTypeLength)
                throw new ArgumentException($"Service type must be at most {MaxTypeLength} characters.");

            description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();

            return (name, Math.Round(price, 2, MidpointRounding.AwayFromZero), type, description);
        }

        private static void EnsureStatusIsValid(ServiceStatus status)
        {
            if (!Enum.IsDefined(typeof(ServiceStatus), status))
                throw new ArgumentException("Invalid service status.");
        }

        // Services are shared by all sport centers and managed by the Admin only.
        private async Task EnsureAdminAsync(Guid adminId)
        {
            if (adminId == Guid.Empty)
                throw new ArgumentException("Invalid admin ID.");

            var user = await _userRepository.GetByIdAsync(adminId);

            var isAdmin = user != null && user.UserRoles.Any(ur =>
                ur.Role != null &&
                string.Equals(ur.Role.RoleName, AdminRole, StringComparison.OrdinalIgnoreCase));

            if (user == null || user.Status != UserStatus.Active || !isAdmin)
                throw new UnauthorizedAccessException("Only an active administrator can manage services.");
        }

        private static ServiceResponseDto ToDto(ServiceEntity s)
        {
            return new ServiceResponseDto
            {
                Id = s.Id,
                ServiceName = s.ServiceName,
                Price = s.Price,
                Type = s.Type,
                Description = s.Description,
                Status = s.Status?.ToString() ?? string.Empty,
                CreatedAt = s.CreatedAt ?? default
            };
        }
    }
}