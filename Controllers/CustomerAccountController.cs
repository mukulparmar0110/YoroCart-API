using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using YoroCart.Api.Data;
using YoroCart.Api.DTOs;

namespace YoroCart.Api.Controllers
{
    [Route("api/Customers")]
    [ApiController]
    [Authorize(Roles = "Customer")]
    public class CustomerAccountController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public CustomerAccountController(ApplicationDbContext context)
        {
            _context = context;
        }

        // ============================================================
        // PUT: api/Customers/me
        // CUSTOMER ONLY
        // Update logged-in customer's profile
        // ============================================================

        [HttpPut("me")]
        public async Task<IActionResult> UpdateMyProfile(
            [FromBody] CustomerUpdateDto dto)
        {
            // Get customer ID from JWT
            var customerIdClaim =
                User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (!int.TryParse(customerIdClaim, out int customerId))
            {
                return Unauthorized();
            }

            // Find logged-in customer
            var customer = await _context.Customers
                .FindAsync(customerId);

            if (customer == null)
            {
                return NotFound();
            }

            // Update profile information
            customer.Email = dto.Email;
            customer.MobileNo = dto.MobileNo;
            customer.Address = dto.Address;

            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}