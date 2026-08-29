namespace YoroCart.Api.DTOs;

public class ProductUpdateDto
{
    public string ProductName { get; set; } = string.Empty;

    public decimal Price { get; set; }

    public string Description { get; set; } = string.Empty;

    public string ProductImage { get; set; } = string.Empty;
}