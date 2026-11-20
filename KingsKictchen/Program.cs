using KingsKitchen.Api.Data;
using KingsKitchen.Api.Data.Seed;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;
using System.Net.Http.Headers;


var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Database: MySQL via Pomelo ----------
// The version is stated explicitly so EF tools (Add-Migration) never need to connect to MySQL.
// Use `new MariaDbServerVersion(new Version(10, 11, 0))` instead if you run MariaDB (e.g. XAMPP).
var connectionString = config.GetConnectionString("DefaultConnection");
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(connectionString, new MySqlServerVersion(new Version(8, 0, 36))));

// ---------- Authentication: JWT bearer ----------
// Options are built lazily, so a missing secret is reported after Build() below, not while EF tools load the app.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;            // keep claim names as issued: sub, email, role
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = config["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = config["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Secret"] ?? "")),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role",                  // makes [Authorize(Roles = "admin")] work
        };
    });

builder.Services.AddAuthorization();

// ---------- CORS: the React storefront ----------
var origins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod()));

// ---------- Controllers + Swagger ----------
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = ctx =>
        {
            var errors = ctx.ModelState
                .Where(e => e.Value?.Errors.Count > 0)
                .SelectMany(e => e.Value!.Errors.Select(x => new { field = e.Key, message = x.ErrorMessage }))
                .ToList();

            return new BadRequestObjectResult(new
            {
                success = false,
                message = "Please check the highlighted fields.",
                code = "VALIDATION_ERROR",
                errors,
            });
        };
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "King's Kitchen API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Paste the access token only (no 'Bearer ' prefix).",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            Array.Empty<string>()
        }
    });
});

// ---------- Application services ----------
builder.Services.AddSingleton<JwtHelper>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddSingleton<IEmailSender, LogEmailSender>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IOrderMessageService, OrderMessageService>();
builder.Services.AddScoped<ICartService, CartService>();
// Orders, Paystack and notification services are added in later phases.
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddHostedService<UnpaidOrderExpiryService>();
builder.Services.AddHttpClient<IPaystackService, PaystackService>(client =>
{
    var baseUrl = (config["Paystack:BaseUrl"] ?? "https://api.paystack.co").TrimEnd('/') + "/";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(20);

    var key = config["Paystack:SecretKey"];
    if (!string.IsNullOrWhiteSpace(key))
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", key);
});
builder.Services.AddScoped<IContactService, ContactService>();
builder.Services.AddScoped<ICustomerService, CustomerService>();

var app = builder.Build();

// ---------- Fail fast on bad configuration ----------
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing.");

var secret = config["Jwt:Secret"];
if (string.IsNullOrWhiteSpace(secret) || Encoding.UTF8.GetByteCount(secret) < 32)
    throw new InvalidOperationException(
        "Jwt:Secret must be at least 32 characters. In development it comes from appsettings.Development.json; " +
        "in production set it with user-secrets or the Jwt__Secret environment variable.");

// ---------- Seed data (runs on app start only, never while EF tools load the app) ----------
using (var scope = app.Services.CreateScope())
{
    await DataSeeder.SeedAsync(scope.ServiceProvider);
}

// ---------- Pipeline ----------
app.UseMiddleware<ExceptionMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();