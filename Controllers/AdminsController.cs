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
    [Authorize(Roles = "Admin")]
    public class AdminsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<Admin> _passwordHasher;
        private readonly IConfiguration _configuration;

        public AdminsController(
            ApplicationDbContext context,
            IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
            _passwordHasher = new PasswordHasher<Admin>();
        }

        // ============================================================
        // GET: api/Admins
        // ADMIN ONLY
        // ============================================================

        [HttpGet]
        public async Task<ActionResult<IEnumerable<AdminResponseDto>>> GetAdmins()
        {
            var admins = await _context.Admins
                .Select(a => new AdminResponseDto
                {
                    AdminId = a.AdminId,
                    Username = a.Username
                })
                .ToListAsync();

            return Ok(admins);
        }

        // ============================================================
        // GET: api/Admins/{id}
        // ADMIN ONLY
        // ============================================================

        [HttpGet("{id}")]
        public async Task<ActionResult<AdminResponseDto>> GetAdmin(
            [FromRoute] int id)
        {
            var admin = await _context.Admins
                .Where(a => a.AdminId == id)
                .Select(a => new AdminResponseDto
                {
                    AdminId = a.AdminId,
                    Username = a.Username
                })
                .FirstOrDefaultAsync();

            if (admin == null)
            {
                return NotFound();
            }

            return Ok(admin);
        }

        // ============================================================
        // POST: api/Admins
        // TEMPORARILY PUBLIC FOR CREATING FIRST ADMIN
        // ============================================================

        [AllowAnonymous]
        [HttpPost]
        public async Task<ActionResult<AdminResponseDto>> CreateAdmin(
            [FromBody] AdminCreateDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Username))
            {
                return BadRequest("Username is required.");
            }

            if (string.IsNullOrWhiteSpace(dto.Password))
            {
                return BadRequest("Password is required.");
            }

            var usernameExists = await _context.Admins
                .AnyAsync(a => a.Username == dto.Username);

            if (usernameExists)
            {
                return BadRequest("Username already exists.");
            }

            var admin = new Admin
            {
                Username = dto.Username
            };

            // Hash password before storing it
            admin.PasswordHash = _passwordHasher.HashPassword(
                admin,
                dto.Password
            );

            _context.Admins.Add(admin);

            await _context.SaveChangesAsync();

            var response = new AdminResponseDto
            {
                AdminId = admin.AdminId,
                Username = admin.Username
            };

            return CreatedAtAction(
                nameof(GetAdmin),
                new { id = admin.AdminId },
                response
            );
        }

        // ============================================================
        // POST: api/Admins/login
        // PUBLIC / ANONYMOUS
        // ============================================================

        [AllowAnonymous]
        [HttpPost("login")]
        public async Task<ActionResult<AdminLoginResponseDto>> Login(
            [FromBody] AdminLoginDto dto)
        {
            // --------------------------------------------------------
            // VALIDATE INPUT
            // --------------------------------------------------------

            if (string.IsNullOrWhiteSpace(dto.Username))
            {
                return BadRequest("Username is required.");
            }

            if (string.IsNullOrWhiteSpace(dto.Password))
            {
                return BadRequest("Password is required.");
            }

            // --------------------------------------------------------
            // FIND ADMIN
            // --------------------------------------------------------

            var admin = await _context.Admins
                .FirstOrDefaultAsync(a => a.Username == dto.Username);

            if (admin == null)
            {
                return Unauthorized("Invalid username or password.");
            }

            // --------------------------------------------------------
            // VERIFY PASSWORD
            // --------------------------------------------------------

            var passwordResult =
                _passwordHasher.VerifyHashedPassword(
                    admin,
                    admin.PasswordHash,
                    dto.Password
                );

            if (passwordResult == PasswordVerificationResult.Failed)
            {
                return Unauthorized("Invalid username or password.");
            }

            // --------------------------------------------------------
            // JWT CONFIGURATION
            // --------------------------------------------------------

            var jwtKey = _configuration["Jwt:Key"];
            var jwtIssuer = _configuration["Jwt:Issuer"];
            var jwtAudience = _configuration["Jwt:Audience"];

            if (string.IsNullOrWhiteSpace(jwtKey))
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "JWT Key configuration is missing."
                );
            }

            if (string.IsNullOrWhiteSpace(jwtIssuer))
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "JWT Issuer configuration is missing."
                );
            }

            if (string.IsNullOrWhiteSpace(jwtAudience))
            {
                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "JWT Audience configuration is missing."
                );
            }

            // --------------------------------------------------------
            // JWT EXPIRATION
            // --------------------------------------------------------

            var expiresInMinutes =
                _configuration.GetValue<int>(
                    "Jwt:ExpiresInMinutes"
                );

            if (expiresInMinutes <= 0)
            {
                expiresInMinutes = 60;
            }

            // --------------------------------------------------------
            // ADMIN JWT CLAIMS
            // --------------------------------------------------------

            var claims = new List<Claim>
            {
                new Claim(
                    ClaimTypes.NameIdentifier,
                    admin.AdminId.ToString()
                ),

                new Claim(
                    ClaimTypes.Name,
                    admin.Username
                ),

                new Claim(
                    ClaimTypes.Role,
                    "Admin"
                )
            };

            // --------------------------------------------------------
            // CREATE SIGNING KEY
            // --------------------------------------------------------

            var securityKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtKey)
            );

            // --------------------------------------------------------
            // CREATE SIGNING CREDENTIALS
            // --------------------------------------------------------

            var credentials = new SigningCredentials(
                securityKey,
                SecurityAlgorithms.HmacSha256
            );

            // --------------------------------------------------------
            // TOKEN EXPIRATION
            // --------------------------------------------------------

            var expiresAt = DateTime.UtcNow.AddMinutes(
                expiresInMinutes
            );

            // --------------------------------------------------------
            // CREATE JWT
            // --------------------------------------------------------

            var token = new JwtSecurityToken(
                issuer: jwtIssuer,
                audience: jwtAudience,
                claims: claims,
                expires: expiresAt,
                signingCredentials: credentials
            );

            // --------------------------------------------------------
            // CONVERT JWT TO STRING
            // --------------------------------------------------------

            var tokenString =
                new JwtSecurityTokenHandler()
                    .WriteToken(token);

            // --------------------------------------------------------
            // LOGIN RESPONSE
            // --------------------------------------------------------

            var loginResponse = new AdminLoginResponseDto
            {
                Message = "Login successful.",

                Token = tokenString,

                ExpiresInMinutes = expiresInMinutes,

                Admin = new AdminResponseDto
                {
                    AdminId = admin.AdminId,
                    Username = admin.Username
                }
            };

            return Ok(loginResponse);
        }
    }
}