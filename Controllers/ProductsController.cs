using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using YoroCart.Api.Data;
using YoroCart.Api.DTOs;
using YoroCart.Api.Models;

namespace YoroCart.Api.Controllers;

[Route("api/[controller]")]
[ApiController]
public class ProductsController : ControllerBase
{
    private readonly ApplicationDbContext _context;

    public ProductsController(ApplicationDbContext context)
    {
        _context = context;
    }

    // ============================================================
    // GET: api/Products
    // PUBLIC
    // Only active products are shown to customers
    // ============================================================

    [AllowAnonymous]
    [HttpGet]
    public async Task<ActionResult<IEnumerable<ProductResponseDto>>> GetProducts()
    {
        var products = await _context.Products
            .Where(p => p.IsActive)
            .Select(p => new ProductResponseDto
            {
                ProductId = p.ProductId,
                ProductName = p.ProductName,
                Price = p.Price,
                Description = p.Description,
                ProductImage = p.ProductImage
            })
            .ToListAsync();

        return Ok(products);
    }

    // ============================================================
    // GET: api/Products/{id}
    // PUBLIC
    // Only active products can be viewed
    // ============================================================

    [AllowAnonymous]
    [HttpGet("{id}")]
    public async Task<ActionResult<ProductResponseDto>> GetProduct(
        [FromRoute] int id)
    {
        var product = await _context.Products
            .Where(p =>
                p.ProductId == id &&
                p.IsActive)
            .Select(p => new ProductResponseDto
            {
                ProductId = p.ProductId,
                ProductName = p.ProductName,
                Price = p.Price,
                Description = p.Description,
                ProductImage = p.ProductImage
            })
            .FirstOrDefaultAsync();

        if (product == null)
        {
            return NotFound();
        }

        return Ok(product);
    }

    // ============================================================
    // POST: api/Products
    // ADMIN ONLY
    // ============================================================

    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ProductResponseDto>> CreateProduct(
        [FromBody] ProductCreateDto dto)
    {
        var product = new Product
        {
            ProductName = dto.ProductName,
            Price = dto.Price,
            Description = dto.Description,
            ProductImage = dto.ProductImage,
            IsActive = true
        };

        _context.Products.Add(product);

        await _context.SaveChangesAsync();

        var response = new ProductResponseDto
        {
            ProductId = product.ProductId,
            ProductName = product.ProductName,
            Price = product.Price,
            Description = product.Description,
            ProductImage = product.ProductImage
        };

        return CreatedAtAction(
            nameof(GetProduct),
            new { id = product.ProductId },
            response);
    }

    // ============================================================
    // PUT: api/Products/{id}
    // ADMIN ONLY
    // ============================================================

    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateProduct(
        [FromRoute] int id,
        [FromBody] ProductUpdateDto dto)
    {
        var product = await _context.Products
            .FindAsync(id);

        if (product == null)
        {
            return NotFound();
        }

        product.ProductName = dto.ProductName;
        product.Price = dto.Price;
        product.Description = dto.Description;
        product.ProductImage = dto.ProductImage;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    // ============================================================
    // DELETE: api/Products/{id}
    // ADMIN ONLY
    //
    // Soft delete:
    // The product is marked inactive instead of being
    // physically removed from the database.
    // This preserves existing order history.
    // ============================================================

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteProduct(
        [FromRoute] int id)
    {
        var product = await _context.Products
            .FindAsync(id);

        if (product == null)
        {
            return NotFound(new
            {
                message = "Product not found."
            });
        }

        // Already inactive
        if (!product.IsActive)
        {
            return NotFound(new
            {
                message = "Product not found."
            });
        }

        // Soft delete
        product.IsActive = false;

        await _context.SaveChangesAsync();

        return NoContent();
    }
}