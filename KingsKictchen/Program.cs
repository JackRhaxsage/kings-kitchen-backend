using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using KingsKitchen.Api.Data;
using KingsKitchen.Api.Data.Seed;
using KingsKitchen.Api.Helpers;
using KingsKitchen.Api.Middleware;
using KingsKitchen.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;
using Serilog.Events;

// A small logger that works before configuration loads, so even a crash during startup reaches a file.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File("Logs/startup-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
    .CreateBootstrapLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    var config = builder.Configuration;

    // ---------- Logging: Serilog, configured in appsettings.json ("Serilog" section) ----------
    builder.Host.UseSerilog((context, services, logger) => logger
        .ReadFrom.Configuration(context.Configuration)
        .ReadFrom.Services(services)
        .Enrich.FromLogContext());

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
    builder.Services.AddHttpContextAccessor();

    // Audit trail
    builder.Services.AddSingleton<AuditService>();
    builder.Services.AddSingleton<IAuditService>(sp => sp.GetRequiredService<AuditService>());
    builder.Services.AddHostedService<AuditWriterService>();
    builder.Services.AddHostedService<AuditCleanupService>();
    builder.Services.AddScoped<IAuditLogService, AuditLogService>();

    builder.Services.AddSingleton<JwtHelper>();
    builder.Services.AddScoped<IAuthService, AuthService>();

    builder.Services.AddSingleton<LogEmailSender>();
    builder.Services.AddHttpClient<BrevoEmailSender>(client => client.Timeout = TimeSpan.FromSeconds(15));
    builder.Services.AddHttpClient<ResendEmailSender>(client => client.Timeout = TimeSpan.FromSeconds(15));
    builder.Services.AddScoped<IEmailSender>(sp =>
    {
        var provider = (config["Email:Provider"] ?? string.Empty).Trim().ToLowerInvariant();
        var hasConfig = !string.IsNullOrWhiteSpace(config["Email:ApiKey"])
            && !string.IsNullOrWhiteSpace(config["Email:FromAddress"]);

        if (provider == "log" || !hasConfig)
            return sp.GetRequiredService<LogEmailSender>();
        if (provider == "resend")
            return sp.GetRequiredService<ResendEmailSender>();
        return sp.GetRequiredService<BrevoEmailSender>();
    });
    builder.Services.AddScoped<IProductService, ProductService>();
    builder.Services.AddScoped<ICategoryService, CategoryService>();
    builder.Services.AddScoped<INotificationService, NotificationService>();
    builder.Services.AddScoped<IOrderService, OrderService>();
    builder.Services.AddScoped<IOrderMessageService, OrderMessageService>();
    builder.Services.AddScoped<ICartService, CartService>();
    builder.Services.AddScoped<IContactService, ContactService>();
    builder.Services.AddScoped<ICustomerService, CustomerService>();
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
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
        await DataSeeder.SeedAsync(scope.ServiceProvider);
    }

    // ---------- Pipeline ----------
    var forwardedHeadersOptions = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    };
    forwardedHeadersOptions.KnownNetworks.Clear();
    forwardedHeadersOptions.KnownProxies.Clear();
    app.UseForwardedHeaders(forwardedHeadersOptions);
    // One log line per request (method, path, status, time, who). Request bodies, passwords and tokens are never logged.
    app.UseSerilogRequestLogging(options =>
    {
        options.GetLevel = (http, _, ex) =>
            ex is not null || http.Response.StatusCode >= 500 ? LogEventLevel.Error
            : http.Response.StatusCode >= 400 ? LogEventLevel.Warning
            : http.Request.Path.StartsWithSegments("/swagger") ? LogEventLevel.Debug
            : LogEventLevel.Information;

        options.EnrichDiagnosticContext = (diagnostics, http) =>
        {
            diagnostics.Set("UserId", http.User.FindFirstValue("sub") ?? "anonymous");
            diagnostics.Set("ClientIp", http.Connection.RemoteIpAddress?.ToString());
        };
    });

    app.UseMiddleware<ExceptionMiddleware>();

    if (app.Environment.IsDevelopment())
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseHttpsRedirection();
    app.UseCors("Frontend");

    var uploadsDir = Path.Combine(
        app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"),
        "uploads");
    Directory.CreateDirectory(uploadsDir);
    app.UseStaticFiles(new StaticFileOptions
    {
        FileProvider = new PhysicalFileProvider(uploadsDir),
        RequestPath = "/uploads",
    });

    app.UseAuthentication();
    app.UseMiddleware<AuditMiddleware>();       // after authentication, so it knows who the caller is
    app.UseAuthorization();

    app.MapControllers();

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)    // EF tools stop the app on purpose; that isn't a crash
{
    Log.Fatal(ex, "The application failed to start or stopped unexpectedly");
    throw;
}
finally
{
    Log.CloseAndFlush();
}