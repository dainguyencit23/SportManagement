using Microsoft.EntityFrameworkCore;
using SportManagement.DTOs.Page;
using SportManagement.DTOs.Services;
using SportManagement.Models;
using SportManagement.Repositories.Interfaces;
using SportManagement.Services.Interfaces;
using ServiceEntity = SportManagement.Models.Services;

namespace SportManagement.Services.Implements
{
    // RULE: Owners manage the add-on services of their own sport centers and choose which fields offer each one.
    public class ServiceCatalogService : IServiceCatalogService
    {
        private const string OwnerRole = "Owner";
        private const int MaxNameLength = 150;
        private const int MaxTypeLength = 50;
        private const decimal MaxPrice = 9_999_999_999_999.99m;
        private const string DuplicateNameMessage = "This sport center already has a service with this name.";
        private readonly IServiceRepository _serviceRepository;
        private readonly ISportCenterRepository _sportCenterRepository;
        private readonly IFieldRepository _fieldRepository;
        private readonly IUserRepository _userRepository;
        private readonly ILogger<ServiceCatalogService> _logger;

        public ServiceCatalogService(
            IServiceRepository serviceRepository,
            ISportCenterRepository sportCenterRepository,
            IFieldRepository fieldRepository,
            IUserRepository userRepository,
            ILogger<ServiceCatalogService> logger)
        {
            _serviceRepository = serviceRepository;
            _sportCenterRepository = sportCenterRepository;
            _fieldRepository = fieldRepository;
            _userRepository = userRepository;
            _logger = logger;
        }

        public async Task<ServiceResponseDto?> GetByIdAsync(Guid serviceId)
        {
            var service = await _serviceRepository.GetByIdAsync(serviceId);
            return service == null ? null : ToDto(service);
        }

        public async Task<PagedResultDto<ServiceResponseDto>> GetActiveAsync(PaginationParams parameters, Guid? sportCenterId = null)
        {
            var (items, total) = await _serviceRepository.GetActiveAsync(parameters.PageNumber, parameters.PageSize, sportCenterId);
            return new PagedResultDto<ServiceResponseDto>(items.Select(ToDto).ToList(), total, parameters.PageNumber, parameters.PageSize);
        }

        public async Task<IEnumerable<ServiceResponseDto>> GetActiveForFieldAsync(Guid fieldId)
        {
            return (await _serviceRepository.GetActiveForFieldAsync(fieldId)).Select(ToDto).ToList();
        }

        public async Task<IEnumerable<ServiceResponseDto>> GetListAsync(ServiceStatus? status, string? keyword, Guid? sportCenterId = null)
        {
            return (await _serviceRepository.GetListAsync(status, keyword, sportCenterId)).Select(ToDto).ToList();
        }

        public async Task<IEnumerable<ServiceResponseDto>> GetByCenterForOwnerAsync(Guid sportCenterId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            await GetOwnedCenterAsync(sportCenterId, ownerId);
            return (await _serviceRepository.GetByCenterAsync(sportCenterId)).Select(ToDto).ToList();
        }

        public Task<bool> IsUsedByBookingAsync(Guid serviceId)
        {
            return _serviceRepository.IsUsedByBookingAsync(serviceId);
        }

        public async Task<ServiceResponseDto> CreateAsync(Guid ownerId, CreateServiceDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureOwnerIsActiveAsync(ownerId);
            var center = await GetOwnedCenterAsync(request.SportCenterId, ownerId);

            var (name, price, type, description) = ValidateData(request.ServiceName, request.Price, request.Type, request.Description);
            EnsureStatusIsValid(request.Status);
            var fieldIds = await ValidateFieldIdsAsync(center.Id, request.FieldIds);

            if (await _serviceRepository.NameExistsAsync(center.Id, name))
                throw new InvalidOperationException(DuplicateNameMessage);

            var entity = new ServiceEntity
            {
                Id = Guid.NewGuid(),
                SportCenterId = center.Id,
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
                if (await _serviceRepository.NameExistsAsync(center.Id, name))
                    throw new InvalidOperationException(DuplicateNameMessage);
                throw;
            }

            if (fieldIds.Count > 0)
                await _serviceRepository.ReplaceServiceFieldsAsync(entity.Id, fieldIds);

            return (await GetByIdAsync(entity.Id))!;
        }

        public async Task<ServiceResponseDto> UpdateAsync(Guid serviceId, Guid ownerId, UpdateServiceDto request)
        {
            ArgumentNullException.ThrowIfNull(request);
            await EnsureOwnerIsActiveAsync(ownerId);
            var service = await GetOwnedServiceAsync(serviceId, ownerId);
            var centerId = service.SportCenterId!.Value;

            var (name, price, type, description) = ValidateData(request.ServiceName, request.Price, request.Type, request.Description);
            var fieldIds = request.FieldIds == null ? null : await ValidateFieldIdsAsync(centerId, request.FieldIds);

            if (await _serviceRepository.NameExistsAsync(centerId, name, service.Id))
                throw new InvalidOperationException(DuplicateNameMessage);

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
                if (await _serviceRepository.NameExistsAsync(centerId, name, service.Id))
                    throw new InvalidOperationException(DuplicateNameMessage);
                throw;
            }

            if (fieldIds != null)
                await _serviceRepository.ReplaceServiceFieldsAsync(service.Id, fieldIds);

            return (await GetByIdAsync(service.Id))!;
        }

        public async Task<ServiceResponseDto> SetStatusAsync(Guid serviceId, Guid ownerId, ServiceStatus status)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            EnsureStatusIsValid(status);

            var service = await GetOwnedServiceAsync(serviceId, ownerId);

            if (service.Status != status)
            {
                service.Status = status;
                await _serviceRepository.UpdateAsync(service);
            }

            return ToDto(service);
        }

        public Task ActivateAsync(Guid serviceId, Guid ownerId) => SetStatusAsync(serviceId, ownerId, ServiceStatus.Active);

        public Task DeactivateAsync(Guid serviceId, Guid ownerId) => SetStatusAsync(serviceId, ownerId, ServiceStatus.Inactive);

        public async Task<ServiceRemovalResult> DeleteAsync(Guid serviceId, Guid ownerId)
        {
            await EnsureOwnerIsActiveAsync(ownerId);
            var service = await GetOwnedServiceAsync(serviceId, ownerId);

            // RULE: A service already in bookings keeps its row (bookings store its price snapshot), so it is only deactivated.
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
                _logger.LogWarning(ex, "Service {ServiceId} became used while being deleted; deactivating it instead.", service.Id);
                await DeactivateEntityAsync(service);
                return ServiceRemovalResult.Deactivated;
            }
        }

        public async Task<IEnumerable<ServiceResponseDto>> SetFieldServicesAsync(Guid fieldId, Guid ownerId, IEnumerable<Guid> serviceIds)
        {
            ArgumentNullException.ThrowIfNull(serviceIds);
            await EnsureOwnerIsActiveAsync(ownerId);

            var field = await _fieldRepository.GetByIdAndOwnerAsync(fieldId, ownerId);
            if (field == null || field.Status == FieldStatus.Inactive)
                throw new KeyNotFoundException("Field not found or you do not own this field.");

            var ids = serviceIds.ToHashSet();
            if (ids.Contains(Guid.Empty))
                throw new ArgumentException("Service IDs must not contain empty GUIDs.");

            // RULE: A field may only offer services of its own sport center.
            var centerServiceIds = (await _serviceRepository.GetByCenterAsync(field.SportCenterId)).Select(s => s.Id).ToHashSet();
            if (!ids.IsSubsetOf(centerServiceIds))
                throw new ArgumentException("Every service must belong to the field's sport center.");

            await _serviceRepository.ReplaceFieldServicesAsync(field.Id, ids);
            return (await _serviceRepository.GetByCenterAsync(field.SportCenterId))
                .Where(s => ids.Contains(s.Id))
                .Select(ToDto)
                .ToList();
        }

        public async Task EnsureOfferedOnFieldAsync(Guid fieldId, IEnumerable<Guid> serviceIds)
        {
            var ids = serviceIds.Distinct().ToList();
            if (ids.Count == 0)
                return;

            var linked = await _serviceRepository.GetLinkedServiceIdsAsync(fieldId, ids);
            if (ids.Any(id => !linked.Contains(id)))
                throw new ArgumentException("One or more add-on services are not offered on this field.");
        }

        private async Task<HashSet<Guid>> ValidateFieldIdsAsync(Guid sportCenterId, IEnumerable<Guid>? fieldIds)
        {
            var ids = (fieldIds ?? Enumerable.Empty<Guid>()).ToHashSet();
            if (ids.Count == 0)
                return ids;
            if (ids.Contains(Guid.Empty))
                throw new ArgumentException("Field IDs must not contain empty GUIDs.");

            var found = await _serviceRepository.GetFieldIdsInCenterAsync(sportCenterId, ids);
            if (found.Count != ids.Count)
                throw new ArgumentException("Every field must belong to the service's sport center.");
            return ids;
        }

        private async Task DeactivateEntityAsync(ServiceEntity service)
        {
            if (service.Status == ServiceStatus.Inactive) return;
            service.Status = ServiceStatus.Inactive;
            await _serviceRepository.UpdateAsync(service);
        }

        private async Task<SportCenters> GetOwnedCenterAsync(Guid sportCenterId, Guid ownerId)
        {
            if (sportCenterId == Guid.Empty)
                throw new ArgumentException("Sport center is required.");
            return await _sportCenterRepository.GetByIdAndOwnerAsync(sportCenterId, ownerId)
                ?? throw new KeyNotFoundException("Sport center not found or you do not own this sport center.");
        }

        private async Task<ServiceEntity> GetOwnedServiceAsync(Guid serviceId, Guid ownerId)
        {
            var service = await _serviceRepository.GetByIdAsync(serviceId);
            // RULE: Legacy global services (no center) can no longer be edited by anyone.
            if (service?.SportCenterId == null || service.SportCenter?.OwnerId != ownerId)
                throw new KeyNotFoundException("Service not found or you do not own this service.");
            return service;
        }

        private static (string Name, decimal Price, string? Type, string? Description) ValidateData(string? name, decimal price, string? type, string? description)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name))
                throw new ArgumentException("Service name is required.");
            if (name.Length > MaxNameLength)
                throw new ArgumentException($"Service name must be at most {MaxNameLength} characters.");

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

        private Task EnsureOwnerIsActiveAsync(Guid ownerId) =>
            RoleGuard.RequireActiveAsync(_userRepository, ownerId, OwnerRole,
                "Your account is not approved to manage services.");

        private static ServiceResponseDto ToDto(ServiceEntity s)
        {
            return new ServiceResponseDto
            {
                Id = s.Id,
                ServiceName = s.ServiceName,
                Price = s.Price,
                Type = s.Type,
                Description = s.Description,
                Status = s.Status.ToString(),
                CreatedAt = s.CreatedAt,
                SportCenterId = s.SportCenterId,
                SportCenterName = s.SportCenter?.CenterName,
                FieldIds = s.FieldServices.Select(fs => fs.FieldId).ToList()
            };
        }
    }
}
