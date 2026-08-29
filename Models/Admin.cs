namespace YoroCart.Api.Models
{
    public class Admin
    {
        public int AdminId { get; set; }

        public string Username { get; set; } = string.Empty;

        public string PasswordHash { get; set; } = string.Empty;
    }
}