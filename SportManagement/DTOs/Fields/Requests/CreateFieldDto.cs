using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Fields
{
    public class CreateFieldDto
    {
        public Guid SportCenterId { get; set; }
        [Required(ErrorMessage = "Field name is required")]
        public string FieldName { get; set; } = string.Empty;
        [Required(ErrorMessage = "Field type is required")]
        public string FieldType { get; set; } = string.Empty;
        public double PricePerSlot { get; set; } = 0.0;
    }
}
