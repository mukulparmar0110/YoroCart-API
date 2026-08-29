namespace YoroCart.Api.DTOs
{
    public class CustomerUpdateDto
    {
        public string Email { get; set; } = string.Empty;
        public string MobileNo { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
    }
}