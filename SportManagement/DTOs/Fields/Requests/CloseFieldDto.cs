using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Fields.Requests
{
    public class CloseFieldDto
    {
        [Required(ErrorMessage = "FieldId is required")]
        public Guid FieldId { get; set; }
        [Required(ErrorMessage = "Closure reason is required")]
        [StringLength(500)]
        public string Reason { get; set; } = string.Empty;
    }
}
