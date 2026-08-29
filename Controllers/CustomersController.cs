using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using YoroCart.Api.Data;
using YoroCart.Api.DTOs;
using YoroCart.Api.Models;

namespace YoroCart.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CustomersController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<Customer> _passwordHasher;
        private readonly IConfiguration _configuration;

        public CustomersController(
            ApplicationDbContext context,
            IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
            _passwordHasher = new PasswordHasher<Customer>();
        }


        // ============================================================
        // GET: api/Customers
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CustomerResponseDto>>> GetCustomers()
        {
            var customers = await _context.Customers
                .Select(c => new CustomerResponseDto
                {
                    CustomerId = c.CustomerId,
                    Email = c.Email,
                    MobileNo = c.MobileNo,
                    Address = c.Address
                })
                .ToListAsync();

            return Ok(customers);
        }


        // ============================================================
        // GET: api/Customers/{id}
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<CustomerResponseDto>> GetCustomer(
            [FromRoute] int id)
        {
            var customer = await _context.Customers
                .Where(c => c.CustomerId == id)
                .Select(c => new CustomerResponseDto
                {
                    CustomerId = c.CustomerId,
                    Email = c.Email,
                    MobileNo = c.MobileNo,
                    Address = c.Address
                })
                .FirstOrDefaultAsync();

            if (customer == null)
            {
                return NotFound();
            }

            return Ok(customer);
        }


        // ============================================================
        // POST: api/Customers
        // PUBLIC CUSTOMER REGISTRATION
        // ============================================================

        [AllowAnonymous]
        [HttpPost]
        public async Task<ActionResult<CustomerResponseDto>> CreateCustomer(
            [FromBody] CustomerCreateDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Email))
            {
                return BadRequest("Email is required.");
            }

            if (string.IsNullOrWhiteSpace(dto.Password))
            {
                return BadRequest("Password is required.");
            }

            var emailExists = await _context.Customers
                .AnyAsync(c => c.Email == dto.Email);

            if (emailExists)
            {
                return BadRequest("Email already exists.");
            }

            var customer = new Customer
            {
                Email = dto.Email,
                MobileNo = dto.MobileNo,
                Address = dto.Address
            };

            // Never store customer passwords as plain text.
            customer.Password = _passwordHasher.HashPassword(
                customer,
                dto.Password
            );

            _context.Customers.Add(customer);

            await _context.SaveChangesAsync();

            var response = new CustomerResponseDto
            {
                CustomerId = customer.CustomerId,
                Email = customer.Email,
                MobileNo = customer.MobileNo,
                Address = customer.Address
            };

            return CreatedAtAction(
                nameof(GetCustomer),
                new { id = customer.CustomerId },
                response
            );
        }


        // ============================================================
        // POST: api/Customers/login
        // PUBLIC CUSTOMER LOGIN
        // ============================================================

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<ActionResult<CustomerLoginResponseDto>> Login(
            [FromBody] CustomerLoginDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Email))
            {
                return BadRequest("Email is required.");
            }

            if (string.IsNullOrWhiteSpace(dto.Password))
            {
                return BadRequest("Password is required.");
            }

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Email == dto.Email);

            if (customer == null)
            {
                return Unauthorized("Invalid email or password.");
            }

            bool passwordValid = false;


            // ========================================================
            // VERIFY PASSWORD
            // ========================================================

            try
            {
                var passwordResult =
                    _passwordHasher.VerifyHashedPassword(
                        customer,
                        customer.Password,
                        dto.Password
                    );

                passwordValid =
                    passwordResult == PasswordVerificationResult.Success ||
                    passwordResult == PasswordVerificationResult.SuccessRehashNeeded;

                // If password needs a stronger hash, update it.
                if (passwordResult ==
                    PasswordVerificationResult.SuccessRehashNeeded)
                {
                    customer.Password =
                        _passwordHasher.HashPassword(
                            customer,
                            dto.Password
                        );

                    await _context.SaveChangesAsync();
                }
            }
            catch
            {
                // ====================================================
                // TEMPORARY COMPATIBILITY FOR OLD CUSTOMERS
                // ====================================================

                if (customer.Password == dto.Password)
                {
                    passwordValid = true;

                    customer.Password =
                        _passwordHasher.HashPassword(
                            customer,
                            dto.Password
                        );

                    await _context.SaveChangesAsync();
                }
            }


            if (!passwordValid)
            {
                return Unauthorized("Invalid email or password.");
            }


            // ========================================================
            // JWT CONFIGURATION
            // ========================================================

            var jwtKey = _configuration["Jwt:Key"];
            var jwtIssuer = _configuration["Jwt:Issuer"];
            var jwtAudience = _configuration["Jwt:Audience"];

            if (string.IsNullOrWhiteSpace(jwtKey) ||
                string.IsNullOrWhiteSpace(jwtIssuer) ||
                string.IsNullOrWhiteSpace(jwtAudience))
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "JWT configuration is missing."
                );
            }

            var expiresInMinutes =
                _configuration.GetValue<int>(
                    "Jwt:ExpiresInMinutes"
                );

            if (expiresInMinutes <= 0)
            {
                expiresInMinutes = 60;
            }


            // ========================================================
            // CUSTOMER JWT CLAIMS
            // ========================================================

            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    customer.CustomerId.ToString()
                ),

                new Claim(
                    ClaimTypes.Name,
                    customer.Email
                ),

                new Claim(
                    ClaimTypes.Role,
                    "Customer"
                )
            };


            // ========================================================
            // JWT SIGNING
            // ========================================================

            var securityKey =
                new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtKey)
                );

            var credentials =
                new SigningCredentials(
                    securityKey,
                    SecurityAlgorithms.HmacSha256
                );

            var expiresAt =
                DateTime.UtcNow.AddMinutes(
                    expiresInMinutes
                );

            var token =
                new JwtSecurityToken(
                    issuer: jwtIssuer,
                    audience: jwtAudience,
                    claims: claims,
                    expires: expiresAt,
                    signingCredentials: credentials
                );

            var tokenString =
                new JwtSecurityTokenHandler()
                    .WriteToken(token);


            // ========================================================
            // LOGIN RESPONSE
            // ========================================================

            var loginResponse =
                new CustomerLoginResponseDto
                {
                    Message = "Customer login successful.",

                    Token = tokenString,

                    ExpiresInMinutes =
                        expiresInMinutes,

                    Customer =
                        new CustomerResponseDto
                        {
                            CustomerId =
                                customer.CustomerId,

                            Email =
                                customer.Email,

                            MobileNo =
                                customer.MobileNo,

                            Address =
                                customer.Address
                        }
                };

            return Ok(loginResponse);
        }


        // ============================================================
        // GET: api/Customers/me
        // CUSTOMER - GET OWN PROFILE
        // ============================================================

        [Authorize(Roles = "Customer")]
        [HttpGet("me")]
        public async Task<ActionResult<CustomerResponseDto>> GetMyProfile()
        {
            // Get CustomerId from JWT
            var customerIdClaim =
                User.FindFirst(
                    ClaimTypes.NameIdentifier
                );

            if (customerIdClaim == null)
            {
                return Unauthorized(
                    "Customer ID not found in token."
                );
            }

            if (!int.TryParse(
                    customerIdClaim.Value,
                    out int customerId))
            {
                return Unauthorized(
                    "Invalid customer ID in token."
                );
            }


            // Find logged-in customer
            var customer =
                await _context.Customers
                    .Where(c =>
                        c.CustomerId == customerId)
                    .Select(c =>
                        new CustomerResponseDto
                        {
                            CustomerId =
                                c.CustomerId,

                            Email =
                                c.Email,

                            MobileNo =
                                c.MobileNo,

                            Address =
                                c.Address
                        })
                    .FirstOrDefaultAsync();


            if (customer == null)
            {
                return NotFound(
                    "Customer account not found."
                );
            }

            return Ok(customer);
        }


        // ============================================================
        // PUT: api/Customers/{id}
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> UpdateCustomer(
            [FromRoute] int id,
            [FromBody] CustomerUpdateDto dto)
        {
            var customer =
                await _context.Customers
                    .FindAsync(id);

            if (customer == null)
            {
                return NotFound();
            }


            var emailExists =
                await _context.Customers
                    .AnyAsync(c =>
                        c.Email == dto.Email &&
                        c.CustomerId != id
                    );

            if (emailExists)
            {
                return BadRequest(
                    "Email already exists."
                );
            }


            customer.Email = dto.Email;
            customer.MobileNo = dto.MobileNo;
            customer.Address = dto.Address;


            // Hash password before saving.
            customer.Password =
                _passwordHasher.HashPassword(
                    customer,
                    dto.Password
                );

            await _context.SaveChangesAsync();

            return NoContent();
        }


        // ============================================================
        // DELETE: api/Customers/{id}
        // ADMIN ONLY
        // ============================================================

        [Authorize(Roles = "Admin")]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteCustomer(
            [FromRoute] int id)
        {
            var customer =
                await _context.Customers
                    .FindAsync(id);

            if (customer == null)
            {
                return NotFound();
            }

            _context.Customers.Remove(customer);

            await _context.SaveChangesAsync();

            return NoContent();
        }
    }
}