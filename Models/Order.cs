namespace YoroCart.Api.Models
{
    public class Order
    {
        public int OrderId { get; set; }

        public DateTime OrderDate { get; set; }

        public int CustomerId { get; set; }

        public string OrderStatus { get; set; } = "Pending";

        // Relationship with Customer
        public Customer? Customer { get; set; }

        // Products inside this order
        public ICollection<OrderItem> OrderItems { get; set; }
            = new List<OrderItem>();
    }
}