namespace YoroCart.Api.DTOs
{
    public class CustomerResponseDto
    {
        public int CustomerId { get; set; }
        public string Email { get; set; } = string.Empty;
        public string MobileNo { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }
}