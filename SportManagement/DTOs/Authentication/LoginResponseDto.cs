namespace SportManagement.DTOs.Authentication
{
    public class LoginResponseDto
    {
        public string AccessToken { get; set; }
        public DateTime ExpirsesAt { get; set; }
        public int UserId { get; set; }
        public string Name { get; set; }
        public List<string> Roles { get; set; }
        public string Status { get; set; }
    }
}
