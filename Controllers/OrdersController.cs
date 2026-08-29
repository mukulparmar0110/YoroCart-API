using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using YoroCart.Api.Data;
using YoroCart.Api.DTOs;
using YoroCart.Api.Models;

namespace YoroCart.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OrdersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public OrdersController(ApplicationDbContext context)
        {
            _context = context;
        }


        // ============================================================
        // GET: api/Orders
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<OrderResponseDto>>> GetOrders()
        {
            var orders = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new OrderResponseDto
                {
                    OrderId = o.OrderId,
                    OrderDate = o.OrderDate,
                    CustomerId = o.CustomerId,
                    OrderStatus = o.OrderStatus,

                    TotalAmount = o.OrderItems
                        .Sum(oi => oi.Price * oi.Quantity),

                    Items = o.OrderItems
                        .Select(oi => new OrderItemResponseDto
                        {
                            OrderItemId = oi.OrderItemId,
                            ProductId = oi.ProductId,

                            ProductName = oi.Product != null
                                ? oi.Product.ProductName
                                : string.Empty,

                            Quantity = oi.Quantity,
                            Price = oi.Price,

                            Subtotal =
                                oi.Price * oi.Quantity
                        })
                        .ToList()
                })
                .ToListAsync();

            return Ok(orders);
        }


        // ============================================================
        // GET: api/Orders/{id}
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpGet("{id}")]
        public async Task<ActionResult<OrderResponseDto>> GetOrder(
            [FromRoute] int id)
        {
            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .Where(o => o.OrderId == id)
                .Select(o => new OrderResponseDto
                {
                    OrderId = o.OrderId,
                    OrderDate = o.OrderDate,
                    CustomerId = o.CustomerId,
                    OrderStatus = o.OrderStatus,

                    TotalAmount = o.OrderItems
                        .Sum(oi => oi.Price * oi.Quantity),

                    Items = o.OrderItems
                        .Select(oi => new OrderItemResponseDto
                        {
                            OrderItemId = oi.OrderItemId,
                            ProductId = oi.ProductId,

                            ProductName = oi.Product != null
                                ? oi.Product.ProductName
                                : string.Empty,

                            Quantity = oi.Quantity,
                            Price = oi.Price,

                            Subtotal =
                                oi.Price * oi.Quantity
                        })
                        .ToList()
                })
                .FirstOrDefaultAsync();

            if (order == null)
            {
                return NotFound();
            }

            return Ok(order);
        }


        // ============================================================
        // GET: api/Orders/my-orders
        // CUSTOMER ONLY
        // GET LOGGED-IN CUSTOMER'S ORDERS
        // ============================================================

        [Authorize(Roles = "Customer")]
        [HttpGet("my-orders")]
        public async Task<ActionResult<IEnumerable<OrderResponseDto>>> GetMyOrders()
        {
            // Get customer ID from JWT token
            var customerIdClaim = User.FindFirst(
                ClaimTypes.NameIdentifier
            )?.Value;

            if (!int.TryParse(
                customerIdClaim,
                out var customerId))
            {
                return Unauthorized();
            }

            var orders = await _context.Orders
                .Where(o => o.CustomerId == customerId)
                .Include(o => o.OrderItems)
                .ThenInclude(oi => oi.Product)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new OrderResponseDto
                {
                    OrderId = o.OrderId,
                    OrderDate = o.OrderDate,
                    CustomerId = o.CustomerId,
                    OrderStatus = o.OrderStatus,

                    TotalAmount = o.OrderItems
                        .Sum(oi => oi.Price * oi.Quantity),

                    Items = o.OrderItems
                        .Select(oi => new OrderItemResponseDto
                        {
                            OrderItemId = oi.OrderItemId,
                            ProductId = oi.ProductId,

                            ProductName = oi.Product != null
                                ? oi.Product.ProductName
                                : string.Empty,

                            Quantity = oi.Quantity,
                            Price = oi.Price,

                            Subtotal =
                                oi.Price * oi.Quantity
                        })
                        .ToList()
                })
                .ToListAsync();

            return Ok(orders);
        }


        // ============================================================
        // POST: api/Orders
        // CUSTOMER ONLY
        // ============================================================

        [Authorize(Roles = "Customer")]
        [HttpPost]
        public async Task<ActionResult<OrderResponseDto>> CreateOrder(
            [FromBody] OrderCreateDto dto)
        {
            // ========================================================
            // 1. GET CUSTOMER ID FROM JWT
            // ========================================================

            var customerIdClaim = User.FindFirst(
                ClaimTypes.NameIdentifier
            )?.Value;

            if (!int.TryParse(
                customerIdClaim,
                out var customerId))
            {
                return Unauthorized();
            }


            // ========================================================
            // 2. VALIDATE CUSTOMER EXISTS
            // ========================================================

            var customerExists = await _context.Customers
                .AnyAsync(c =>
                    c.CustomerId == customerId
                );

            if (!customerExists)
            {
                return BadRequest(
                    "Customer does not exist."
                );
            }


            // ========================================================
            // 3. VALIDATE ORDER CONTAINS PRODUCTS
            // ========================================================

            if (
                dto.Items == null ||
                dto.Items.Count == 0
            )
            {
                return BadRequest(
                    "Order must contain at least one product."
                );
            }


            // ========================================================
            // 4. VALIDATE QUANTITIES
            // ========================================================

            if (
                dto.Items.Any(
                    item => item.Quantity <= 0
                )
            )
            {
                return BadRequest(
                    "Quantity must be greater than zero."
                );
            }


            // ========================================================
            // 5. GET PRODUCT IDS
            // ========================================================

            var productIds = dto.Items
                .Select(item => item.ProductId)
                .Distinct()
                .ToList();


            // ========================================================
            // 6. LOAD PRODUCTS FROM DATABASE
            // ========================================================

            var products = await _context.Products
                .Where(p =>
                    productIds.Contains(
                        p.ProductId
                    )
                )
                .ToListAsync();


            // ========================================================
            // 7. VALIDATE ALL PRODUCTS EXIST
            // ========================================================

            if (
                products.Count !=
                productIds.Count
            )
            {
                return BadRequest(
                    "One or more products do not exist."
                );
            }


            // ========================================================
            // 8. CREATE ORDER
            //
            // IMPORTANT:
            // CustomerId comes from JWT.
            // We do NOT trust CustomerId sent by frontend.
            // ========================================================

            var order = new Order
            {
                CustomerId = customerId,
                OrderDate = DateTime.UtcNow,
                OrderStatus = "Pending"
            };


            // ========================================================
            // 9. CREATE ORDER ITEMS
            //
            // PRICE ALWAYS COMES FROM DATABASE
            // ========================================================

            foreach (var item in dto.Items)
            {
                var product = products
                    .First(p =>
                        p.ProductId ==
                        item.ProductId
                    );

                var orderItem = new OrderItem
                {
                    ProductId = product.ProductId,

                    Quantity = item.Quantity,

                    // Never trust frontend price
                    Price = product.Price
                };

                order.OrderItems.Add(
                    orderItem
                );
            }


            // ========================================================
            // 10. SAVE ORDER
            // ========================================================

            _context.Orders.Add(order);

            await _context.SaveChangesAsync();


            // ========================================================
            // 11. BUILD RESPONSE
            // ========================================================

            var response = new OrderResponseDto
            {
                OrderId = order.OrderId,
                OrderDate = order.OrderDate,
                CustomerId = order.CustomerId,
                OrderStatus = order.OrderStatus,

                TotalAmount = order.OrderItems
                    .Sum(
                        oi =>
                            oi.Price *
                            oi.Quantity
                    ),

                Items = order.OrderItems
                    .Select(oi =>
                    {
                        var product = products
                            .First(p =>
                                p.ProductId ==
                                oi.ProductId
                            );

                        return new OrderItemResponseDto
                        {
                            OrderItemId =
                                oi.OrderItemId,

                            ProductId =
                                oi.ProductId,

                            ProductName =
                                product.ProductName,

                            Quantity =
                                oi.Quantity,

                            Price =
                                oi.Price,

                            Subtotal =
                                oi.Price *
                                oi.Quantity
                        };
                    })
                    .ToList()
            };


            return CreatedAtAction(
                nameof(GetOrder),
                new
                {
                    id = order.OrderId
                },
                response
            );
        }


        // ============================================================
        // PUT: api/Orders/{id}/status
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/status")]
        public async Task<IActionResult> UpdateOrderStatus(
            [FromRoute] int id,
            [FromBody] OrderStatusUpdateDto dto)
        {
            // 1. Find order
            var order = await _context.Orders
                .FindAsync(id);

            if (order == null)
            {
                return NotFound();
            }


            // ========================================================
            // 2. ALLOWED STATUSES
            // ========================================================

            var allowedStatuses = new[]
            {
                "Pending",
                "Confirmed",
                "Processing",
                "Shipped",
                "Delivered",
                "Cancelled"
            };


            // ========================================================
            // 3. VALIDATE STATUS
            // ========================================================

            if (
                string.IsNullOrWhiteSpace(
                    dto.OrderStatus
                ) ||
                !allowedStatuses.Contains(
                    dto.OrderStatus
                )
            )
            {
                return BadRequest(
                    "Invalid order status. Allowed values are: " +
                    "Pending, Confirmed, Processing, Shipped, " +
                    "Delivered, Cancelled."
                );
            }


            // ========================================================
            // 4. UPDATE STATUS
            // ========================================================

            order.OrderStatus =
                dto.OrderStatus;


            // ========================================================
            // 5. SAVE CHANGES
            // ========================================================

            await _context.SaveChangesAsync();


            // ========================================================
            // 6. RETURN UPDATED STATUS
            // ========================================================

            return Ok(new
            {
                order.OrderId,
                order.OrderStatus
            });
        }


        // ============================================================
        // DELETE: api/Orders/{id}
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteOrder(
            [FromRoute] int id)
        {
            var order = await _context.Orders
                .FindAsync(id);

            if (order == null)
            {
                return NotFound();
            }


            _context.Orders.Remove(
                order
            );

            await _context.SaveChangesAsync();


            return NoContent();
        }
    }
}