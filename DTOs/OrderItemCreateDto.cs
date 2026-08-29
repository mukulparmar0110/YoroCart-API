namespace YoroCart.Api.DTOs
{
    public class OrderItemCreateDto
    {
        public int ProductId { get; set; }

        public int Quantity { get; set; }
    }
}