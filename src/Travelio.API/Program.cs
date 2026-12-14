using System.Net;
using System.Net.Mail;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Travelio.API.Filters;
using Travelio.API.Middleware;
using Travelio.API.Services;
using Travelio.Application;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Features.Auth;
using Travelio.Infrastructure;
using Travelio.Infrastructure.Identity;
using Travelio.Infrastructure.Persistence;
using Travelio.Infrastructure.Persistence.Seed;
using Travelio.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.Configure<AuthCookieOptions>(builder.Configuration.GetSection(AuthCookieOptions.SectionName));
builder.Services.AddSingleton<AuthCookieManager>();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-Token";
    options.Cookie.Name = "__Host-TravelioCsrf";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.Path = "/";
});

builder.Services.AddTravelioApplication();
builder.Services.AddTravelioInfrastructure(builder.Configuration);
if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddScoped<IProviderPaymentGateway, DevelopmentProviderPaymentGateway>();
}
else
{
    builder.Services.AddScoped<IProviderPaymentGateway, UnavailableProviderPaymentGateway>();
}

builder.Services.AddControllers(options =>
{
    options.Filters.Add<FluentValidationActionFilter>();
})
.AddJsonOptions(options =>
{
    options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "TRAVELIO Backend API",
        Version = "v1",
        Description = "Egypt Tourism Discovery and Budget-Aware Experience Planning Platform (Cairo/Giza, Luxor, Aswan MVP). Restaurants/cafes, transportation services, online payments, and full booking are excluded per revised SRS v1.1."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT Bearer token."
    });

    options.AddSecurityDefinition("GuestToken", new OpenApiSecurityScheme
    {
        Name = "X-Guest-Token",
        Type = SecuritySchemeType.ApiKey,
        In = ParameterLocation.Header,
        Description = "Opaque guest token obtained from POST /api/v1/auth/guest-session."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
var allowAnyDevOrigin = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing");
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendPolicy", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
        }
        else if (allowAnyDevOrigin)
        {
            policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod();
        }
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, ct) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
        {
            context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        }
        else
        {
            context.HttpContext.Response.Headers.RetryAfter = "60";
        }

        context.HttpContext.Response.ContentType = "application/problem+json";
        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Too Many Requests",
            Detail = "Rate limit exceeded. Please retry later.",
            Instance = context.HttpContext.Request.Path
        };
        await context.HttpContext.Response.WriteAsync(JsonSerializer.Serialize(problem), ct);
    };

    options.AddPolicy("auth", context =>
    {
        var limit = Math.Max(1, context.RequestServices.GetRequiredService<IConfiguration>()
            .GetValue<int?>("RateLimiting:AuthPermitLimit") ?? 30);
        return RateLimitPartition.GetFixedWindowLimiter(
            GetIpPartitionKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    options.AddPolicy("planning", context =>
    {
        var limit = Math.Max(1, context.RequestServices.GetRequiredService<IConfiguration>()
            .GetValue<int?>("RateLimiting:PlanningPermitLimit") ?? 20);
        return RateLimitPartition.GetFixedWindowLimiter(
            GetUserOrIpPartitionKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });

    options.AddPolicy("reporting", context =>
    {
        var limit = Math.Max(1, context.RequestServices.GetRequiredService<IConfiguration>()
            .GetValue<int?>("RateLimiting:ReportingPermitLimit") ?? 20);
        return RateLimitPartition.GetFixedWindowLimiter(
            GetUserOrIpPartitionKey(context),
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 2;

    // Preserve default loopback proxy trust to prevent arbitrary X-Forwarded-For spoofing;
    // allow explicit reverse-proxy IPs via ForwardedHeaders:KnownProxies when configured.
    var knownProxies = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
    foreach (var proxy in knownProxies)
    {
        if (IPAddress.TryParse(proxy, out var ip))
        {
            options.KnownProxies.Add(ip);
        }
    }
});

builder.Services
    .AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database", tags: ["ready"]);

var app = builder.Build();

ProductionConfigurationValidator.Validate(app.Environment, app.Configuration);

app.UseForwardedHeaders();
app.UseMiddleware<GlobalExceptionMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c => c.SwaggerEndpoint("/swagger/v1/swagger.json", "TRAVELIO API v1"));
}
else
{
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseCors("FrontendPolicy");
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
app.UseMiddleware<CsrfProtectionMiddleware>();

app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

if (app.Environment.IsDevelopment())
{
    app.MapPost(
        "/_development/email-verification-token",
        async (
            HttpContext context,
            ResendVerificationRequest request,
            UserManager<ApplicationUser> userManager) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers.Pragma = "no-cache";

            var remoteAddress = context.Connection.RemoteIpAddress;
            if (context.Request.Headers.ContainsKey("Origin") ||
                !IsLoopbackHost(context.Request.Host.Host) ||
                remoteAddress is not null && !IsLoopbackAddress(remoteAddress))
            {
                return Results.NotFound();
            }

            if (string.IsNullOrWhiteSpace(request.Email))
            {
                return Results.BadRequest();
            }

            var user = await userManager.FindByEmailAsync(request.Email.Trim());
            if (user is null || user.IsDeleted || user.EmailConfirmed)
            {
                return Results.NotFound();
            }

            var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            return Results.Ok(new { userId = user.Id, token });
        })
        .ExcludeFromDescription();
}

// Optional startup migration & sample data seeding controlled via configuration
var migrateOnStartup = builder.Configuration.GetValue<bool>("Database:MigrateOnStartup");
var seedOnStartup = builder.Configuration.GetValue<bool>("Database:SeedOnStartup");
var seedCoreDataOnStartup = builder.Configuration.GetValue<bool>("Database:SeedCoreDataOnStartup");
if (migrateOnStartup || seedOnStartup || seedCoreDataOnStartup)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<TravelioDbContext>();
    if (migrateOnStartup)
    {
        await db.Database.MigrateAsync();
    }
    if (seedOnStartup || seedCoreDataOnStartup)
    {
        var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleMgr = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        await TravelioDataSeeder.SeedAsync(
            db,
            userMgr,
            roleMgr,
            includeDemoUsersAndSampleCatalog: seedOnStartup && app.Environment.IsDevelopment());
    }
}

app.Run();

static string GetIpPartitionKey(HttpContext context) =>
    $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";

static bool IsLoopbackHost(string host) =>
    host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ||
    IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address);

static bool IsLoopbackAddress(IPAddress address) =>
    IPAddress.IsLoopback(address) ||
    address.IsIPv4MappedToIPv6 && IPAddress.IsLoopback(address.MapToIPv4());

static string GetUserOrIpPartitionKey(HttpContext context)
{
    if (context.User?.Identity?.IsAuthenticated == true)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            return $"user:{userId}";
        }
    }

    return GetIpPartitionKey(context);
}

public static class ProductionConfigurationValidator
{
    public static void Validate(IHostEnvironment environment, IConfiguration configuration)
    {
        if (environment.IsDevelopment() || environment.IsEnvironment("Testing"))
        {
            return;
        }

        var errors = new List<string>();

        var allowedHosts = configuration["AllowedHosts"]?
            .Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        if (allowedHosts.Length == 0 || allowedHosts.Any(host => host == "*" || host.Contains('*')))
        {
            errors.Add("AllowedHosts must list the production host names and must not contain a wildcard.");
        }

        var connStr = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connStr))
        {
            errors.Add("ConnectionStrings:DefaultConnection must be configured in production.");
        }

        var signingKey = configuration["Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
        {
            errors.Add("Jwt:SigningKey must be configured with at least 32 characters in production.");
        }

        if (!configuration.GetValue<bool>("Auth:UseHttpOnlyCookies"))
        {
            errors.Add("Auth:UseHttpOnlyCookies must be true in production.");
        }

        var smtpPort = configuration.GetValue<int?>("Email:SmtpPort");
        var smtpUsername = configuration["Email:Username"];
        var smtpPassword = configuration["Email:Password"];
        if (!configuration.GetValue<bool>("Email:Enabled") ||
            string.IsNullOrWhiteSpace(configuration["Email:SmtpHost"]) ||
            string.IsNullOrWhiteSpace(configuration["Email:FromAddress"]) ||
            smtpPort is null or < 1 or > 65535 ||
            !MailAddress.TryCreate(configuration["Email:FromAddress"], out _) ||
            !configuration.GetValue<bool>("Email:UseSsl") ||
            (string.IsNullOrWhiteSpace(smtpUsername) != string.IsNullOrWhiteSpace(smtpPassword)))
        {
            errors.Add("Email delivery must be enabled with a valid SMTP host, port, sender address, and complete optional credentials in production.");
        }

        var knownProxies = configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>() ?? [];
        if (knownProxies.Length == 0 || knownProxies.Any(proxy => !IPAddress.TryParse(proxy, out _)))
        {
            errors.Add("ForwardedHeaders:KnownProxies must list the trusted reverse-proxy IP addresses in production.");
        }

        var keyRingPath = configuration["DataProtection:KeyRingPath"];
        if (string.IsNullOrWhiteSpace(keyRingPath) || !Path.IsPathRooted(keyRingPath))
        {
            errors.Add("DataProtection:KeyRingPath must be an absolute path to persistent keys in production.");
        }

        var evidenceStoragePath = configuration["EvidenceStorage:RootPath"];
        if (string.IsNullOrWhiteSpace(evidenceStoragePath) || !Path.IsPathRooted(evidenceStoragePath))
        {
            errors.Add("EvidenceStorage:RootPath must be an absolute path to persistent provider evidence in production.");
        }

        if (configuration.GetValue<bool>("Database:SeedOnStartup"))
        {
            errors.Add("Database:SeedOnStartup must be false in production to prevent demo account creation.");
        }

        if (configuration.GetValue<bool>("Database:MigrateOnStartup"))
        {
            errors.Add("Database:MigrateOnStartup must be false in production; apply migrations through a controlled deployment step.");
        }

        if (!configuration.GetValue<bool>("Database:SeedCoreDataOnStartup"))
        {
            errors.Add("Database:SeedCoreDataOnStartup must be true to ensure required roles and MVP regions exist.");
        }

        var origins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        foreach (var origin in origins)
        {
            if (string.IsNullOrWhiteSpace(origin) || origin.Contains('*'))
            {
                errors.Add($"Cors:AllowedOrigins contains invalid wildcard or empty origin '{origin}'.");
                continue;
            }

            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback))
            {
                errors.Add($"Cors:AllowedOrigins entry '{origin}' must use HTTPS in production.");
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException(
                "Production configuration validation failed: " + string.Join(" ", errors));
        }
    }
}

public partial class Program { }
