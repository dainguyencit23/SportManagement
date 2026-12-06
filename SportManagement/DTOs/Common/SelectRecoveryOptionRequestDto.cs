using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;
public class SelectRecoveryOptionRequestDto
{
    [Required(ErrorMessage = "SelectedOptionId is required")]
    public Guid? SelectedOptionId { get; set; }
}
