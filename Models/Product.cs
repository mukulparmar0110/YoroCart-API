namespace YoroCart.Api.Models
{
    public class Product
    {
        public int ProductId { get; set; }

        public string ProductName { get; set; } = string.Empty;

        public decimal Price { get; set; }

        public string Description { get; set; } = string.Empty;

        public string ProductImage { get; set; } = string.Empty;

        // Soft delete flag
        public bool IsActive { get; set; } = true;

        // Navigation property
        public ICollection<OrderItem> OrderItems { get; set; }
            = new List<OrderItem>();
    }
}