using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Features.Auth;
using Travelio.Infrastructure.Identity;
using Travelio.Infrastructure.Persistence;
using Travelio.Infrastructure.Services;

namespace Travelio.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddTravelioInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddDataProtection()
            .SetApplicationName("Travelio.API");

        services.AddOptions<KeyManagementOptions>()
            .Configure<IConfiguration, ILoggerFactory>((options, cfg, loggerFactory) =>
            {
                var keyRingPath = cfg["DataProtection:KeyRingPath"];
                if (!string.IsNullOrWhiteSpace(keyRingPath))
                {
                    var dir = Directory.CreateDirectory(Path.GetFullPath(keyRingPath));
                    options.XmlRepository = new FileSystemXmlRepository(dir, loggerFactory);
                }
            });

        // Bind configuration sections (never hardcoded secrets)
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AiPlannerOptions>(configuration.GetSection(AiPlannerOptions.SectionName));
        services.Configure<MapServiceOptions>(configuration.GetSection(MapServiceOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<EvidenceStorageOptions>(configuration.GetSection(EvidenceStorageOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");

        services.AddDbContext<TravelioDbContext>(options =>
            options.UseSqlServer(connectionString, sql =>
                sql.MigrationsAssembly(typeof(TravelioDbContext).Assembly.FullName)));

        services.AddScoped<IApplicationDbContext>(sp => sp.GetRequiredService<TravelioDbContext>());

        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 8;
            options.User.RequireUniqueEmail = true;
            options.SignIn.RequireConfirmedEmail = true;
        })
        .AddRoles<IdentityRole<Guid>>()
        .AddEntityFrameworkStores<TravelioDbContext>()
        .AddSignInManager()
        .AddDefaultTokenProviders();

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer();

        // Bind JwtBearerOptions lazily via IOptions<JwtOptions> so late configuration sources (e.g. WebApplicationFactory, user secrets, env vars) apply.
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((options, jwtOptionsAccessor) =>
            {
                var jwt = jwtOptionsAccessor.Value;
                var useHttpOnlyCookies = configuration.GetValue<bool>("Auth:UseHttpOnlyCookies");
                SecurityKey? signingKey = !string.IsNullOrWhiteSpace(jwt.SigningKey)
                    ? new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey))
                    : null;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = signingKey,
                    ClockSkew = TimeSpan.FromMinutes(1)
                };
                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        if (useHttpOnlyCookies &&
                            string.IsNullOrWhiteSpace(context.Token) &&
                            context.Request.Cookies.TryGetValue(AuthCookieDefaults.AccessTokenName, out var cookieToken))
                        {
                            context.Token = cookieToken;
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        if (!Guid.TryParse(userId, out var parsedUserId))
                        {
                            context.Fail("The access token does not identify a valid account.");
                            return;
                        }

                        var db = context.HttpContext.RequestServices.GetRequiredService<TravelioDbContext>();
                        var accountIsActive = await db.Users
                            .AsNoTracking()
                            .AnyAsync(
                                user => user.Id == parsedUserId && !user.IsDeleted,
                                context.HttpContext.RequestAborted);

                        if (!accountIsActive)
                        {
                            context.Fail("The account associated with this access token is no longer active.");
                        }
                    }
                };
            });

        services.AddScoped<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddScoped<ITokenService, TokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IEmailService, SmtpEmailService>();
        services.AddScoped<IEvidenceStorageService, LocalEncryptedEvidenceStorageService>();

        services.AddHttpClient<IAiPlannerService, GroundedOpenAiCompatiblePlannerService>();
        services.AddHttpClient<IMapGeocodingService, MapGeocodingService>();

        return services;
    }
}
