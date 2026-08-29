namespace YoroCart.Api.DTOs
{
    public class AdminLoginResponseDto
    {
        public string Message { get; set; } = string.Empty;

        public string Token { get; set; } = string.Empty;

        public int ExpiresInMinutes { get; set; }

        public AdminResponseDto Admin { get; set; } = new();
    }
}