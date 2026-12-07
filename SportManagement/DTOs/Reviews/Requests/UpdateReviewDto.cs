using System.ComponentModel.DataAnnotations;

namespace SportManagement.DTOs.Reviews
{
    public class UpdateReviewDto
    {
        [Range(1, 5)]
        public int Rating { get; set; } = 5;
        public string? Comment { get; set; }
    }
}
