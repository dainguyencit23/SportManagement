namespace SportManagement.DTOs.Authentication
{
    public class LoginResponseDto
    {
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;   
        public DateTime ExpiresAt { get; set; }                    
        public int UserId { get; set; }                          
        public string Name { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
        public string Status { get; set; } = string.Empty;
    }
}