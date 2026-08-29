using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using System.Text;
using System.Text.Json.Serialization;
using YoroCart.Api.Data;

var builder = WebApplication.CreateBuilder(args);

// ============================================================
// RENDER PORT CONFIGURATION
// ============================================================

var port = Environment.GetEnvironmentVariable("PORT");

if (!string.IsNullOrWhiteSpace(port))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
}

// ============================================================
// FORWARDED HEADERS CONFIGURATION
// ============================================================

// Render terminates HTTPS at its proxy and forwards the request
// to the ASP.NET application internally over HTTP.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;

    // Required when running behind Render's proxy.
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

// ============================================================
// JSON OPTIONS
// ============================================================

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.NumberHandling =
        JsonNumberHandling.Strict;
});

// ============================================================
// CONTROLLERS
// ============================================================

builder.Services.AddControllers();

// ============================================================
// CORS
// ============================================================

var allowedOrigins =
    builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactFrontend", policy =>
    {
        if (allowedOrigins != null && allowedOrigins.Length > 0)
        {
            policy
                .WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
        else
        {
            policy
                .WithOrigins("http://localhost:5173")
                .AllowAnyHeader()
                .AllowAnyMethod();
        }
    });
});

// ============================================================
// ENTITY FRAMEWORK CORE + POSTGRESQL (NEON)
// ============================================================

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Database connection string is not configured."
    );
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString)
);

// ============================================================
// JWT CONFIGURATION
// ============================================================

var jwtKey = builder.Configuration["Jwt:Key"];
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];

if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException(
        "JWT Key is not configured."
    );
}

if (string.IsNullOrWhiteSpace(jwtIssuer))
{
    throw new InvalidOperationException(
        "JWT Issuer is not configured."
    );
}

if (string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException(
        "JWT Audience is not configured."
    );
}

// ============================================================
// JWT AUTHENTICATION
// ============================================================

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,

                IssuerSigningKey =
                    new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwtKey)
                    ),

                ValidateIssuer = true,
                ValidIssuer = jwtIssuer,

                ValidateAudience = true,
                ValidAudience = jwtAudience,

                ValidateLifetime = true,

                ClockSkew = TimeSpan.Zero,

                RoleClaimType =
                    System.Security.Claims.ClaimTypes.Role
            };
    });

// ============================================================
// AUTHORIZATION
// ============================================================

builder.Services.AddAuthorization();

// ============================================================
// OPENAPI
// ============================================================

builder.Services.AddOpenApi(options =>
{
    // ========================================================
    // JWT BEARER SECURITY SCHEME
    // ========================================================

    options.AddDocumentTransformer(
        (document, context, cancellationToken) =>
        {
            document.Components ??=
                new OpenApiComponents();

            document.Components.SecuritySchemes ??=
                new Dictionary<string, IOpenApiSecurityScheme>();

            document.Components.SecuritySchemes["Bearer"] =
                new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,

                    Description =
                        "Enter your JWT token."
                };

            return Task.CompletedTask;
        });

    // ========================================================
    // JWT SECURITY REQUIREMENT
    // ========================================================

    options.AddOperationTransformer(
        (operation, context, cancellationToken) =>
        {
            var hasAllowAnonymous =
                context.Description
                    .ActionDescriptor
                    .EndpointMetadata
                    .OfType<AllowAnonymousAttribute>()
                    .Any();

            if (hasAllowAnonymous)
            {
                return Task.CompletedTask;
            }

            operation.Security ??=
                new List<OpenApiSecurityRequirement>();

            operation.Security.Add(
                new OpenApiSecurityRequirement
                {
                    [
                        new OpenApiSecuritySchemeReference(
                            "Bearer",
                            context.Document
                        )
                    ] = new List<string>()
                });

            return Task.CompletedTask;
        });
});

// ============================================================
// BUILD APPLICATION
// ============================================================

var app = builder.Build();

// ============================================================
// FORWARDED HEADERS
// IMPORTANT: MUST BE EARLY IN THE PIPELINE
// ============================================================

app.UseForwardedHeaders();

// ============================================================
// OPENAPI + SWAGGER UI
// ============================================================

// Keep Swagger available in Development and Production
app.MapOpenApi();

app.UseSwaggerUI(options =>
{
    options.SwaggerEndpoint(
        "/openapi/v1.json",
        "Yoro Cart API v1"
    );
});

// ============================================================
// MIDDLEWARE
// ============================================================

// Only redirect HTTPS outside Render production.
if (!app.Environment.IsProduction())
{
    app.UseHttpsRedirection();
}

// CORS MUST run before Authentication/Authorization
app.UseCors("ReactFrontend");

// Authentication MUST come before Authorization
app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();