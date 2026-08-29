namespace YoroCart.Api.Models
{
    public class Customer
    {
        public int CustomerId { get; set; }

        public string Email { get; set; } = string.Empty;

        public string MobileNo { get; set; } = string.Empty;

        public string Password { get; set; } = string.Empty;

        public string Address { get; set; } = string.Empty;

        // Navigation property
        public ICollection<Order> Orders { get; set; }
            = new List<Order>();
    }
}