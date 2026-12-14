using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Travelio.Application.Common.Services;
using Travelio.Application.Features.Activities;
using Travelio.Application.Features.Admin;
using Travelio.Application.Features.Attractions;
using Travelio.Application.Features.Guides;
using Travelio.Application.Features.Moderation;
using Travelio.Application.Features.Planning;
using Travelio.Application.Features.SouvenirShops;
using Travelio.Application.Features.Subscriptions;

namespace Travelio.Application;

public static class ApplicationServiceCollectionExtensions
{
    public static IServiceCollection AddTravelioApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(ApplicationServiceCollectionExtensions).Assembly);

        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<IAttractionService, AttractionService>();
        services.AddScoped<IActivityService, ActivityService>();
        services.AddScoped<IGuideAndProviderService, GuideAndProviderService>();
        services.AddScoped<ISouvenirShopService, SouvenirShopService>();
        services.AddScoped<IProviderSubscriptionService, ProviderSubscriptionService>();
        services.AddScoped<ITripPlanningService, TripPlanningService>();
        services.AddScoped<IModerationService, ModerationService>();
        services.AddScoped<IAdminManagementService, AdminManagementService>();

        return services;
    }
}
