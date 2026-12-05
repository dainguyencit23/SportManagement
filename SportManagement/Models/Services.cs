using System.ComponentModel.DataAnnotations;

namespace SportManagement.Models
{
    public enum ServiceStatus
    {
        Active = 1,
        Inactive = 2,
        OutOfStock = 3
    }

    public class Services
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();
        [Required(ErrorMessage = "Service name is required")]
        public string ServiceName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Price is required")]
        public decimal Price { get; set; } = 0m;
        public string? Type { get; set; }
        public string? Description { get; set; }
        public ServiceStatus Status { get; set; } = ServiceStatus.Active;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        // ADDED: The sport center that sells this service; null only for legacy global services kept for old bookings.
        public Guid? SportCenterId { get; set; }
        public virtual SportCenters? SportCenter { get; set; }
        public virtual ICollection<FieldServices> FieldServices { get; set; } = new List<FieldServices>();
        public virtual ICollection<BookingServices> BookingServices { get; set; } = new List<BookingServices>();
    }
}
