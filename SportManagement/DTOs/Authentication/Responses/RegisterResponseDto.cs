namespace SportManagement.DTOs.Authentication
{
    public class RegisterResponseDto
    {
        public Guid UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
        public string Status { get; set; } = string.Empty;   // Active (player) or Pending (owner)
    }
}
