using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Common.Requests;

// ADDED: Request body for accepting a recovery option; the recovery id comes from the route.
/// <summary>The replacement option the player picks.</summary>
public class SelectRecoveryOptionRequestDto
{
    [Required(ErrorMessage = "SelectedOptionId is required")]
    public Guid? SelectedOptionId { get; set; }
}
