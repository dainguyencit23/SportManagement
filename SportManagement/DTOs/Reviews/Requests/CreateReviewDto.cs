using SportManagement.Models;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SportManagement.DTOs.Reviews
{
    public class CreateReviewDto
    {
        public Guid? BookingId { get; set; }
        [Range(1, 5)]
        public int Rating { get; set; } = 5;
        public string? Comment { get; set; }
    }
}
