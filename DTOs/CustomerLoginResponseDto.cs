namespace YoroCart.Api.DTOs
{
    public class CustomerLoginResponseDto
    {
        public string Message { get; set; } = string.Empty;

        public string Token { get; set; } = string.Empty;

        public int ExpiresInMinutes { get; set; }

        public CustomerResponseDto Customer { get; set; } = null!;
    }
}