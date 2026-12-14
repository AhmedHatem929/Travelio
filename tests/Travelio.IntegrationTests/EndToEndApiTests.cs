using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Identity;
using Travelio.Application.Common.Interfaces;
using Travelio.Application.Common.Models;
using Travelio.Application.Common.Services;
using Travelio.Application.Features.Activities;
using Travelio.Application.Features.Admin;
using Travelio.Application.Features.Attractions;
using Travelio.Application.Features.Auth;
using Travelio.Application.Features.Guides;
using Travelio.Application.Features.Moderation;
using Travelio.Application.Features.Planning;
using Travelio.Application.Features.SouvenirShops;
using Travelio.Application.Features.Subscriptions;
using Travelio.Domain.Enums;
using Travelio.Domain.Exceptions;
using Travelio.Infrastructure.Identity;
using Travelio.Infrastructure.Persistence;

namespace Travelio.IntegrationTests;

public class EndToEndApiTests : IClassFixture<TravelioWebApplicationFactory>
{
    private readonly TravelioWebApplicationFactory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public EndToEndApiTests(TravelioWebApplicationFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ReadinessEndpoint_ReportsDatabaseConnectivity()
    {
        var response = await _client.GetAsync("/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task DiscoveryEndpoints_ReturnRegionsAttractionsActivitiesGuidesAndSouvenirShops()
    {
        var regions = await _client.GetFromJsonAsync<List<RegionDto>>("/api/v1/regions", JsonOptions);
        Assert.NotNull(regions);
        Assert.Equal(3, regions.Count);
        Assert.Contains(regions, r => r.Code == "cairo-giza");
        Assert.Contains(regions, r => r.Code == "luxor");
        Assert.Contains(regions, r => r.Code == "aswan");

        var attractions = await _client.GetFromJsonAsync<PagedResult<DestinationListDto>>(
            "/api/v1/attractions?regionCode=cairo-giza&wheelchairAccessibleOnly=true", JsonOptions);
        Assert.NotNull(attractions);
        Assert.NotEmpty(attractions.Items);
        Assert.All(attractions.Items, d => Assert.True(d.WheelchairAccessible));

        var giza = await _client.GetFromJsonAsync<DestinationDetailDto>(
            "/api/v1/attractions/giza-pyramids-plateau", JsonOptions);
        Assert.NotNull(giza);
        Assert.NotEmpty(giza.ExternalTicketDisclosure);
        Assert.NotEmpty(giza.FactSources);

        // Philae Temple has intentionally unknown admission cost -> must be null, never 0
        var philae = await _client.GetFromJsonAsync<DestinationDetailDto>(
            "/api/v1/attractions/philae-temple-aswan", JsonOptions);
        Assert.NotNull(philae);
        Assert.Contains(philae.CostEstimates, c => c.IsUnknown && c.MinAmount is null);

        var activities = await _client.GetFromJsonAsync<PagedResult<ActivityListDto>>(
            "/api/v1/activities", JsonOptions);
        Assert.NotNull(activities);
        Assert.NotEmpty(activities.Items);

        var guides = await _client.GetFromJsonAsync<PagedResult<GuideListDto>>(
            "/api/v1/guides?language=French&verifiedOnly=true", JsonOptions);
        Assert.NotNull(guides);
        Assert.NotEmpty(guides.Items);
        Assert.All(guides.Items, g => Assert.Equal(VerificationStatus.Verified, g.VerificationStatus));

        var shops = await _client.GetFromJsonAsync<PagedResult<SouvenirShopListDto>>(
            "/api/v1/souvenir-shops", JsonOptions);
        Assert.NotNull(shops);
        Assert.Contains(shops.Items, s => s.CommercialStatus == CommercialStatus.Sponsored && !string.IsNullOrWhiteSpace(s.CommercialDisclosureLabel));

        var trustGuide = await _client.GetFromJsonAsync<List<TrustGuideArticleDto>>("/api/v1/trust-guide", JsonOptions);
        Assert.NotNull(trustGuide);
        Assert.NotEmpty(trustGuide);
    }

    [Fact]
    public async Task GuestItinerary_GenerateEditRecalculateExportAndShare_WorksWithAiFallback()
    {
        var guestSession = await (await _client.PostAsync("/api/v1/auth/guest-session", null))
            .Content.ReadFromJsonAsync<GuestSessionResponse>(JsonOptions);
        Assert.NotNull(guestSession);
        Assert.False(string.IsNullOrWhiteSpace(guestSession.GuestToken));

        var planRequest = new GeneratePlanRequest(
            RegionCode: "cairo-giza",
            StartArea: "Giza",
            StartDate: null,
            DurationDays: 2,
            PartySize: 2,
            BudgetAmount: 1500m,
            BudgetCurrency: "EGP",
            Interests: ["history", "museums"],
            Pace: TripPace.Moderate,
            AccessibilityRequired: true,
            IncludeTourGuide: true,
            PreferredGuideLanguage: "English",
            IncludeOptionalSouvenirs: true,
            UseAiWhenAvailable: true);

        using var reqMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trips/plan")
        {
            Content = JsonContent.Create(planRequest)
        };
        reqMsg.Headers.Add("X-Guest-Token", guestSession.GuestToken);

        var createResp = await _client.SendAsync(reqMsg);
        Assert.Equal(HttpStatusCode.Created, createResp.StatusCode);

        var itinerary = await createResp.Content.ReadFromJsonAsync<ItineraryDto>(JsonOptions);
        Assert.NotNull(itinerary);
        Assert.True(itinerary.AiFallbackUsed); // AI key is intentionally unconfigured in tests -> deterministic fallback
        Assert.NotEmpty(itinerary.Stops);
        Assert.True(itinerary.BudgetBreakdown.IsOverBudget); // Guide + GEM + Giza for 2 people exceeds 1500 EGP
        Assert.NotNull(itinerary.ShareCode);

        // Edit stops -> keep only first destination stop and recalculate
        var firstStop = itinerary.Stops.First(s => s.StopType == ItineraryStopType.Destination);
        var editReq = new UpdateItineraryStopsRequest([new StopEditInput(firstStop.StopType, firstStop.EntityId, 1, 1)]);
        using var editMsg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/itineraries/{itinerary.Id}/stops")
        {
            Content = JsonContent.Create(editReq)
        };
        editMsg.Headers.Add("X-Guest-Token", guestSession.GuestToken);

        var editResp = await _client.SendAsync(editMsg);
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
        var updated = await editResp.Content.ReadFromJsonAsync<ItineraryDto>(JsonOptions);
        Assert.NotNull(updated);
        Assert.Equal(2, updated.Version);
        Assert.Single(updated.Stops);

        // Shared read-only view without token
        var shared = await _client.GetFromJsonAsync<ItineraryDto>($"/api/v1/itineraries/shared/{itinerary.ShareCode}", JsonOptions);
        Assert.NotNull(shared);
        Assert.Equal(updated.Id, shared.Id);

        // Offline export
        using var exportMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/itineraries/{itinerary.Id}/export");
        exportMsg.Headers.Add("X-Guest-Token", guestSession.GuestToken);
        var exportResp = await _client.SendAsync(exportMsg);
        Assert.Equal(HttpStatusCode.OK, exportResp.StatusCode);
    }

    [Fact]
    public async Task RbacBoundaries_EnforceSeparateEditorModeratorAndAdminPermissions()
    {
        var editorToken = await LoginAsync("editor@travelio.demo", "Travelio@Demo123!");
        var moderatorToken = await LoginAsync("moderator@travelio.demo", "Travelio@Demo123!");
        var adminToken = await LoginAsync("admin@travelio.demo", "Travelio@Demo123!");

        // Editor CAN view stale sources, CANNOT access admin provider queue or admin users
        using var editorStale = CreateAuthRequest(HttpMethod.Get, "/api/v1/admin/sources/stale", editorToken);
        var staleResp = await _client.SendAsync(editorStale);
        Assert.Equal(HttpStatusCode.OK, staleResp.StatusCode);
        var staleReport = await staleResp.Content.ReadFromJsonAsync<StaleContentReportDto>(JsonOptions);
        Assert.NotNull(staleReport);
        Assert.NotEmpty(staleReport.StaleFactSources); // Philae fact is seeded as stale!

        using var editorProviders = CreateAuthRequest(HttpMethod.Get, "/api/v1/admin/providers", editorToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(editorProviders)).StatusCode);

        // Moderator CAN view reports queue, CANNOT access admin users/roles or content tools
        using var modReports = CreateAuthRequest(HttpMethod.Get, "/api/v1/admin/reports", moderatorToken);
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(modReports)).StatusCode);

        using var modUsers = CreateAuthRequest(HttpMethod.Get, "/api/v1/admin/users", moderatorToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(modUsers)).StatusCode);

        // Admin CAN access analytics & audit logs
        using var adminAnalytics = CreateAuthRequest(HttpMethod.Get, "/api/v1/admin/analytics/summary", adminToken);
        var analyticsResp = await _client.SendAsync(adminAnalytics);
        Assert.Equal(HttpStatusCode.OK, analyticsResp.StatusCode);
    }

    [Fact]
    public async Task ProviderOnboarding_EvidenceEncryptionAndAdminVerification_WritesAuditLog()
    {
        var applicant = await RegisterAndConfirmAsync(new RegisterRequest(
            $"provider-role-{Guid.NewGuid():N}@example.test",
            "TravelioPass123",
            "Provider Role Applicant",
            "en",
            true));
        var providerToken = applicant.AccessToken!;
        var adminToken = await LoginAsync("admin@travelio.demo", "Travelio@Demo123!");

        using var form = new MultipartFormDataContent();
        var meta = JsonSerializer.Serialize(new ProviderOnboardingRequest(
            ProviderType.TourGuide,
            "Tariq Aswan Guide",
            "Experienced Nubian and Aswan heritage guide.",
            3,
            ["English", "Arabic"],
            ["Nubian Culture", "Philae"],
            PriceBasis.PerDay,
            1500m,
            2000m,
            "EGP",
            "Guide Syndicate Card",
            "Available on request",
            "tariq.aswan@example.com",
            "+201000000001",
            "Aswan, Egypt",
            "Independent licensed guide",
            null,
            24.0889m,
            32.8998m,
            []));
        form.Add(new StringContent(meta), "metadataJson");

        var pdfBytes = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 }; // %PDF-1.4 header
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fileContent, "evidenceFile", "license.pdf");

        using var onboardReq = CreateAuthRequest(HttpMethod.Post, "/api/v1/providers/onboarding", providerToken);
        onboardReq.Content = form;
        var onboardResp = await _client.SendAsync(onboardReq);
        Assert.Equal(HttpStatusCode.Created, onboardResp.StatusCode);
        var createdProvider = await onboardResp.Content.ReadFromJsonAsync<GuideDetailDto>(JsonOptions);
        Assert.NotNull(createdProvider);
        Assert.Equal(VerificationStatus.Pending, createdProvider.VerificationStatus);
        var pendingGuides = await _client.GetFromJsonAsync<PagedResult<GuideListDto>>(
            "/api/v1/guides?regionCode=aswan", JsonOptions);
        Assert.NotNull(pendingGuides);
        Assert.DoesNotContain(pendingGuides.Items, guide => guide.Id == createdProvider.Id);

        // Non-admin cannot download evidence
        using var unauthEvidence = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/providers/{createdProvider.Id}/evidence", providerToken);
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(unauthEvidence)).StatusCode);

        using var selfPromotionReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/admin/users/{applicant.UserId}/roles",
            providerToken);
        selfPromotionReq.Content = JsonContent.Create(new AssignRoleRequest("Provider"));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(selfPromotionReq)).StatusCode);

        using var prematurePromotionReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/admin/users/{applicant.UserId}/roles",
            adminToken);
        prematurePromotionReq.Content = JsonContent.Create(new AssignRoleRequest("Provider"));
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(prematurePromotionReq)).StatusCode);

        // Admin downloads decrypted evidence
        using var adminEvidence = CreateAuthRequest(HttpMethod.Get, $"/api/v1/admin/providers/{createdProvider.Id}/evidence", adminToken);
        var evidenceResp = await _client.SendAsync(adminEvidence);
        Assert.Equal(HttpStatusCode.OK, evidenceResp.StatusCode);
        var downloadedBytes = await evidenceResp.Content.ReadAsByteArrayAsync();
        Assert.Equal(pdfBytes, downloadedBytes);

        // Admin verifies provider
        using var decisionReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/admin/providers/{createdProvider.Id}/application-decision",
            adminToken);
        decisionReq.Content = JsonContent.Create(new ProviderApplicationDecisionRequest(
            ProviderApplicationStatus.Approved,
            "Verified syndicate license"));
        var decisionResp = await _client.SendAsync(decisionReq);
        Assert.Equal(HttpStatusCode.OK, decisionResp.StatusCode);
        var verifiedProvider = await decisionResp.Content.ReadFromJsonAsync<ProviderApplicationDto>(JsonOptions);
        Assert.NotNull(verifiedProvider);
        Assert.Equal(ProviderApplicationStatus.Approved, verifiedProvider.ApplicationStatus);
        Assert.Equal(VerificationStatus.Verified, verifiedProvider.VerificationStatus);
        var promotedLoginResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(applicant.Email!, "TravelioPass123"));
        Assert.Equal(HttpStatusCode.OK, promotedLoginResponse.StatusCode);
        var promotedLogin = await promotedLoginResponse.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(promotedLogin);
        Assert.Contains("Provider", promotedLogin.Roles);
        providerToken = promotedLogin.AccessToken!;

        using var planReq = CreateAuthRequest(
            HttpMethod.Put,
            "/api/v1/admin/providers/subscription-plans/TourGuide",
            adminToken);
        planReq.Content = JsonContent.Create(new UpdateProviderSubscriptionPlanRequest(1m, "EGP", true, true));
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(planReq)).StatusCode);

        using var checkoutReq = CreateAuthRequest(
            HttpMethod.Post,
            "/api/v1/provider-subscriptions/me",
            providerToken);
        var checkoutResp = await _client.SendAsync(checkoutReq);
        Assert.Equal(HttpStatusCode.Created, checkoutResp.StatusCode);
        var checkout = await checkoutResp.Content.ReadFromJsonAsync<ProviderSubscriptionCheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);
        Assert.Equal(ProviderSubscriptionStatus.PendingPayment, checkout.Subscription.Status);
        var unpaidGuides = await _client.GetFromJsonAsync<PagedResult<GuideListDto>>(
            "/api/v1/guides?regionCode=aswan", JsonOptions);
        Assert.NotNull(unpaidGuides);
        Assert.DoesNotContain(unpaidGuides.Items, guide => guide.Id == createdProvider.Id);

        using (var scope = _factory.Services.CreateScope())
        {
            var invalidAmountGateway = new ReplayedWebhookGateway(new VerifiedPaymentEvent(
                $"invalid-amount-event-{Guid.NewGuid():N}",
                checkout.ProviderReference,
                checkout.Subscription.MonthlyPrice + 1m,
                checkout.Subscription.Currency,
                true,
                DateTimeOffset.UtcNow));
            var subscriptionService = CreateSubscriptionService(scope.ServiceProvider, invalidAmountGateway);
            var failedPayment = await subscriptionService.ProcessWebhookAsync(
                ReadOnlyMemory<byte>.Empty,
                new Dictionary<string, string>());
            Assert.Equal(ProviderSubscriptionStatus.Failed, failedPayment.Status);
            Assert.Equal(ProviderPaymentStatus.Failed, failedPayment.PaymentStatus);
        }

        using var retryCheckoutReq = CreateAuthRequest(
            HttpMethod.Post,
            "/api/v1/provider-subscriptions/me",
            providerToken);
        var retryCheckoutResp = await _client.SendAsync(retryCheckoutReq);
        Assert.Equal(HttpStatusCode.Created, retryCheckoutResp.StatusCode);
        var paidCheckout = await retryCheckoutResp.Content.ReadFromJsonAsync<ProviderSubscriptionCheckoutDto>(JsonOptions);
        Assert.NotNull(paidCheckout);
        Assert.NotEqual(checkout.Subscription.Id, paidCheckout.Subscription.Id);

        using var simulatePaymentReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/provider-subscriptions/me/{paidCheckout.Subscription.Id}/simulate-payment",
            providerToken);
        var paidResp = await _client.SendAsync(simulatePaymentReq);
        Assert.Equal(HttpStatusCode.OK, paidResp.StatusCode);
        var activeSubscription = await paidResp.Content.ReadFromJsonAsync<ProviderSubscriptionDto>(JsonOptions);
        Assert.NotNull(activeSubscription);
        Assert.Equal(ProviderSubscriptionStatus.Active, activeSubscription.Status);
        Assert.NotNull(activeSubscription.RenewalAt);

        using var rejectedWebhook = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/provider-subscriptions/webhook")
        {
            Content = JsonContent.Create(new
            {
                providerReference = paidCheckout.ProviderReference,
                succeeded = true
            })
        };
        Assert.Equal(HttpStatusCode.Forbidden, (await _client.SendAsync(rejectedWebhook)).StatusCode);

        using var renewReq = CreateAuthRequest(
            HttpMethod.Post,
            "/api/v1/provider-subscriptions/me",
            providerToken);
        var renewResp = await _client.SendAsync(renewReq);
        Assert.True(
            renewResp.StatusCode == HttpStatusCode.Created,
            $"Expected renewal checkout to be created, received {(int)renewResp.StatusCode}: {await renewResp.Content.ReadAsStringAsync()}");
        var renewalCheckout = await renewResp.Content.ReadFromJsonAsync<ProviderSubscriptionCheckoutDto>(JsonOptions);
        Assert.NotNull(renewalCheckout);
        Assert.Equal(paidCheckout.Subscription.Id, renewalCheckout.Subscription.Id);

        using var simulateRenewalReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/provider-subscriptions/me/{renewalCheckout.Subscription.Id}/simulate-payment",
            providerToken);
        var renewedResp = await _client.SendAsync(simulateRenewalReq);
        Assert.Equal(HttpStatusCode.OK, renewedResp.StatusCode);
        var renewedSubscription = await renewedResp.Content.ReadFromJsonAsync<ProviderSubscriptionDto>(JsonOptions);
        Assert.NotNull(renewedSubscription);
        Assert.True(renewedSubscription.RenewalAt > activeSubscription.RenewalAt);

        using (var scope = _factory.Services.CreateScope())
        {
            var replayGateway = new ReplayedWebhookGateway(new VerifiedPaymentEvent(
                $"distinct-event-{Guid.NewGuid():N}",
                renewalCheckout.ProviderReference,
                renewalCheckout.Subscription.MonthlyPrice,
                renewalCheckout.Subscription.Currency,
                true,
                DateTimeOffset.UtcNow));
            var subscriptionService = CreateSubscriptionService(scope.ServiceProvider, replayGateway);

            await Assert.ThrowsAsync<ConflictException>(() =>
                subscriptionService.ProcessWebhookAsync(
                    ReadOnlyMemory<byte>.Empty,
                    new Dictionary<string, string>()));
        }

        var visibleGuides = await _client.GetFromJsonAsync<PagedResult<GuideListDto>>(
            "/api/v1/guides?regionCode=aswan", JsonOptions);
        Assert.NotNull(visibleGuides);
        Assert.Contains(visibleGuides.Items, guide => guide.Id == createdProvider.Id);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TravelioDbContext>();
            var subscription = await db.ProviderSubscriptions.FindAsync(renewalCheckout.Subscription.Id);
            Assert.NotNull(subscription);
            subscription.RenewalAt = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        var expiredGuides = await _client.GetFromJsonAsync<PagedResult<GuideListDto>>(
            "/api/v1/guides?regionCode=aswan", JsonOptions);
        Assert.NotNull(expiredGuides);
        Assert.DoesNotContain(expiredGuides.Items, guide => guide.Id == createdProvider.Id);

        using var expiredSubscriptionsReq = CreateAuthRequest(
            HttpMethod.Get,
            "/api/v1/provider-subscriptions/me",
            providerToken);
        var expiredSubscriptionsResp = await _client.SendAsync(expiredSubscriptionsReq);
        Assert.Equal(HttpStatusCode.OK, expiredSubscriptionsResp.StatusCode);
        var expiredSubscriptions = await expiredSubscriptionsResp.Content
            .ReadFromJsonAsync<PagedResult<ProviderSubscriptionDto>>(JsonOptions);
        Assert.NotNull(expiredSubscriptions);
        Assert.Contains(
            expiredSubscriptions.Items,
            subscription => subscription.Id == renewalCheckout.Subscription.Id &&
                subscription.Status == ProviderSubscriptionStatus.Expired);

        using var reactivateCheckoutReq = CreateAuthRequest(
            HttpMethod.Post,
            "/api/v1/provider-subscriptions/me",
            providerToken);
        var reactivateCheckoutResp = await _client.SendAsync(reactivateCheckoutReq);
        Assert.Equal(HttpStatusCode.Created, reactivateCheckoutResp.StatusCode);
        var reactivateCheckout = await reactivateCheckoutResp.Content
            .ReadFromJsonAsync<ProviderSubscriptionCheckoutDto>(JsonOptions);
        Assert.NotNull(reactivateCheckout);
        using var reactivatePaymentReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/provider-subscriptions/me/{reactivateCheckout.Subscription.Id}/simulate-payment",
            providerToken);
        var reactivatedResp = await _client.SendAsync(reactivatePaymentReq);
        Assert.Equal(HttpStatusCode.OK, reactivatedResp.StatusCode);
        var reactivatedSubscription = await reactivatedResp.Content
            .ReadFromJsonAsync<ProviderSubscriptionDto>(JsonOptions);
        Assert.NotNull(reactivatedSubscription);
        Assert.Equal(ProviderSubscriptionStatus.Active, reactivatedSubscription.Status);

        using var cancelReq = CreateAuthRequest(
            HttpMethod.Delete,
            $"/api/v1/provider-subscriptions/me/{reactivateCheckout.Subscription.Id}",
            providerToken);
        var cancelResp = await _client.SendAsync(cancelReq);
        Assert.Equal(HttpStatusCode.OK, cancelResp.StatusCode);
        var cancelledSubscription = await cancelResp.Content.ReadFromJsonAsync<ProviderSubscriptionDto>(JsonOptions);
        Assert.NotNull(cancelledSubscription);
        Assert.Equal(ProviderSubscriptionStatus.Cancelled, cancelledSubscription.Status);

        var afterCancellation = await _client.GetFromJsonAsync<PagedResult<GuideListDto>>(
            "/api/v1/guides?regionCode=aswan", JsonOptions);
        Assert.NotNull(afterCancellation);
        Assert.DoesNotContain(afterCancellation.Items, guide => guide.Id == createdProvider.Id);

        using var suspendReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/admin/providers/{createdProvider.Id}/decision",
            adminToken);
        suspendReq.Content = JsonContent.Create(new VerificationDecisionRequest(
            VerificationStatus.Suspended,
            "Automated suspension verification"));
        var suspendedResp = await _client.SendAsync(suspendReq);
        Assert.Equal(HttpStatusCode.OK, suspendedResp.StatusCode);
        var suspendedProvider = await suspendedResp.Content.ReadFromJsonAsync<GuideDetailDto>(JsonOptions);
        Assert.NotNull(suspendedProvider);
        Assert.Equal(VerificationStatus.Suspended, suspendedProvider.VerificationStatus);
        using var suspendedApplicationReq = CreateAuthRequest(
            HttpMethod.Get,
            "/api/v1/providers/me/application",
            providerToken);
        var suspendedApplication = await (await _client.SendAsync(suspendedApplicationReq))
            .Content.ReadFromJsonAsync<ProviderApplicationDto>(JsonOptions);
        Assert.NotNull(suspendedApplication);
        Assert.Equal(ProviderApplicationStatus.Suspended, suspendedApplication.ApplicationStatus);

        var otherAuth = await RegisterAndConfirmAsync(new RegisterRequest(
            $"other-provider-{Guid.NewGuid():N}@example.com",
            "TravelioPass123",
            "Other Traveler",
            "en",
            true));

        using var rejectedApplicationForm = new MultipartFormDataContent();
        var rejectedMetadata = JsonSerializer.Serialize(new ProviderOnboardingRequest(
            ProviderType.SouvenirShopOwner,
            "Aswan Artisan Shop",
            "Locally made Nubian crafts and textiles.",
            3,
            [],
            ["Textiles", "Crafts"],
            null,
            null,
            null,
            null,
            "Business Registration",
            null,
            otherAuth.Email!,
            "+201000000099",
            "Aswan, Egypt",
            "Independent artisan cooperative",
            null,
            null,
            null,
            []));
        rejectedApplicationForm.Add(new StringContent(rejectedMetadata), "metadataJson");
        var rejectedEvidence = new ByteArrayContent([0x25, 0x50, 0x44, 0x46, 0x2D, 0x31]);
        rejectedEvidence.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        rejectedApplicationForm.Add(rejectedEvidence, "evidenceFile", "business-registration.pdf");
        using var rejectedOnboardReq = CreateAuthRequest(
            HttpMethod.Post,
            "/api/v1/providers/onboarding",
            otherAuth.AccessToken!);
        rejectedOnboardReq.Content = rejectedApplicationForm;
        var rejectedOnboardResp = await _client.SendAsync(rejectedOnboardReq);
        Assert.Equal(HttpStatusCode.Created, rejectedOnboardResp.StatusCode);
        var rejectedProvider = await rejectedOnboardResp.Content.ReadFromJsonAsync<GuideDetailDto>(JsonOptions);
        Assert.NotNull(rejectedProvider);
        Assert.Equal(ProviderType.SouvenirShopOwner, rejectedProvider.ProviderType);

        using var rejectApplicationReq = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/admin/providers/{rejectedProvider.Id}/application-decision",
            adminToken);
        rejectApplicationReq.Content = JsonContent.Create(new ProviderApplicationDecisionRequest(
            ProviderApplicationStatus.Rejected,
            "Automated rejection verification"));
        var rejectApplicationResp = await _client.SendAsync(rejectApplicationReq);
        Assert.Equal(HttpStatusCode.OK, rejectApplicationResp.StatusCode);
        var rejectedDecision = await rejectApplicationResp.Content.ReadFromJsonAsync<ProviderApplicationDto>(JsonOptions);
        Assert.NotNull(rejectedDecision);
        Assert.Equal(ProviderApplicationStatus.Rejected, rejectedDecision.ApplicationStatus);

        using var otherCancelReq = CreateAuthRequest(
            HttpMethod.Delete,
            $"/api/v1/provider-subscriptions/me/{checkout.Subscription.Id}",
            otherAuth.AccessToken!);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(otherCancelReq)).StatusCode);

        // Audit log contains verification decision
        using var auditReq = CreateAuthRequest(HttpMethod.Get, "/api/v1/admin/audit-logs?entityType=Provider", adminToken);
        var auditPage = await (await _client.SendAsync(auditReq)).Content.ReadFromJsonAsync<PagedResult<AuditLogDto>>(JsonOptions);
        Assert.NotNull(auditPage);
        Assert.Contains(auditPage.Items, a => a.Action == "Provider.ApplicationDecision" && a.EntityId == createdProvider.Id.ToString());
    }

    [Theory]
    [InlineData(ProviderType.SouvenirShopOwner)]
    [InlineData(ProviderType.ActivityProvider)]
    public async Task NonGuideProviderApplication_AdminApprovalGrantsProviderRole(ProviderType providerType)
    {
        var applicant = await RegisterAndConfirmAsync(new RegisterRequest(
            $"provider-{providerType}-{Guid.NewGuid():N}@example.test",
            "TravelioPass123",
            $"{providerType} Applicant",
            "en",
            true));
        var adminToken = await LoginAsync("admin@travelio.demo", "Travelio@Demo123!");
        var metadata = JsonSerializer.Serialize(new ProviderOnboardingRequest(
            providerType,
            $"{providerType} Local Test",
            "Locally operated provider profile for integration testing.",
            3,
            [],
            ["Local services"],
            null,
            null,
            null,
            null,
            "Operating license",
            null,
            applicant.Email!,
            "+201000000099",
            "Aswan, Egypt",
            "Integration-test business details.",
            null,
            null,
            null,
            []),
            JsonOptions);

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(metadata), "metadataJson");
        var evidence = new ByteArrayContent([0x25, 0x50, 0x44, 0x46, 0x2D, 0x31]);
        evidence.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(evidence, "evidenceFile", "provider-evidence.pdf");

        using var applicationRequest = CreateAuthRequest(
            HttpMethod.Post,
            "/api/v1/providers/onboarding",
            applicant.AccessToken!);
        applicationRequest.Content = form;
        var applicationResponse = await _client.SendAsync(applicationRequest);
        Assert.Equal(HttpStatusCode.Created, applicationResponse.StatusCode);
        var submitted = await applicationResponse.Content.ReadFromJsonAsync<GuideDetailDto>(JsonOptions);
        Assert.NotNull(submitted);
        Assert.Equal(providerType, submitted.ProviderType);
        Assert.Equal(VerificationStatus.Pending, submitted.VerificationStatus);

        using var decisionRequest = CreateAuthRequest(
            HttpMethod.Post,
            $"/api/v1/admin/providers/{submitted.Id}/application-decision",
            adminToken);
        decisionRequest.Content = JsonContent.Create(new ProviderApplicationDecisionRequest(
            ProviderApplicationStatus.Approved,
            "Integration test approval"));
        var decisionResponse = await _client.SendAsync(decisionRequest);
        Assert.Equal(HttpStatusCode.OK, decisionResponse.StatusCode);

        using var loginResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(applicant.Email!, "TravelioPass123"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var promoted = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(promoted);
        Assert.Contains("Provider", promoted.Roles);

        using var ownApplicationRequest = CreateAuthRequest(
            HttpMethod.Get,
            "/api/v1/providers/me/application",
            promoted.AccessToken!);
        var ownApplicationResponse = await _client.SendAsync(ownApplicationRequest);
        Assert.Equal(HttpStatusCode.OK, ownApplicationResponse.StatusCode);
        var ownApplication = await ownApplicationResponse.Content.ReadFromJsonAsync<ProviderApplicationDto>(JsonOptions);
        Assert.NotNull(ownApplication);
        Assert.Equal(providerType, ownApplication.ProviderType);
        Assert.Equal(ProviderApplicationStatus.Approved, ownApplication.ApplicationStatus);
    }

    [Fact]
    public async Task ReportSubmission_And_ModeratorResolution_WorksEndToEnd()
    {
        var moderatorToken = await LoginAsync("moderator@travelio.demo", "Travelio@Demo123!");
        var shops = await _client.GetFromJsonAsync<PagedResult<SouvenirShopListDto>>("/api/v1/souvenir-shops", JsonOptions);
        var shopId = shops!.Items[0].Id;

        var reportResp = await _client.PostAsJsonAsync("/api/v1/reports", new CreateReportRequest(
            TargetEntityType.SouvenirShop, shopId, "PricingMismatch", "Posted tag price differs from listing note."));
        Assert.Equal(HttpStatusCode.Created, reportResp.StatusCode);
        var report = await reportResp.Content.ReadFromJsonAsync<ReportCaseDto>(JsonOptions);
        Assert.NotNull(report);
        Assert.StartsWith("TRV-", report.CaseNumber);

        using var resolveReq = CreateAuthRequest(HttpMethod.Patch, $"/api/v1/admin/reports/{report.Id}", moderatorToken);
        resolveReq.Content = JsonContent.Create(new UpdateReportCaseRequest(
            ReportStatus.Resolved, "Reviewed shop receipt note", true, false, "Clarified pricing note with shop."));
        var resolveResp = await _client.SendAsync(resolveReq);
        Assert.Equal(HttpStatusCode.OK, resolveResp.StatusCode);
        var resolved = await resolveResp.Content.ReadFromJsonAsync<ReportCaseDto>(JsonOptions);
        Assert.NotNull(resolved);
        Assert.Equal(ReportStatus.Resolved, resolved.Status);
        Assert.NotNull(resolved.ProviderContactedAt);
    }

    [Fact]
    public async Task RegisterLoginInquiryAndConfirmedReview_WorkflowWorks()
    {
        var uniqueEmail = $"newtraveler-{Guid.NewGuid():N}@example.com";
        var auth = await RegisterAndConfirmAsync(new RegisterRequest(
            uniqueEmail, "TravelioPass123", "Layla Ahmed", "en", true));

        // Submit inquiry to Cairo guide
        var guides = await _client.GetFromJsonAsync<PagedResult<GuideListDto>>("/api/v1/guides?regionCode=cairo-giza", JsonOptions);
        var guideId = guides!.Items[0].Id;

        using var inqReq = CreateAuthRequest(HttpMethod.Post, "/api/v1/inquiries", auth.AccessToken!);
        inqReq.Content = JsonContent.Create(new CreateInquiryRequest(guideId, null, "2026-12-20", 2, "Interested in a 1-day Giza tour."));
        var inqResp = await _client.SendAsync(inqReq);
        Assert.Equal(HttpStatusCode.Created, inqResp.StatusCode);
        var inquiry = await inqResp.Content.ReadFromJsonAsync<InquiryDto>(JsonOptions);
        Assert.NotNull(inquiry);

        // Guide marks inquiry as Responded
        var guideToken = await LoginAsync("guide.cairo@travelio.demo", "Travelio@Demo123!");
        using var respReq = CreateAuthRequest(HttpMethod.Patch, $"/api/v1/inquiries/{inquiry.Id}/status", guideToken);
        respReq.Content = JsonContent.Create(new UpdateInquiryStatusRequest(InquiryStatus.Responded, "Happy to guide you on Dec 20!"));
        Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(respReq)).StatusCode);

        // Traveler submits review tied to responded inquiry
        using var revReq = CreateAuthRequest(HttpMethod.Post, "/api/v1/reviews", auth.AccessToken!);
        revReq.Content = JsonContent.Create(new CreateReviewRequest(TargetEntityType.Provider, guideId, inquiry.Id, 5, "Prompt, informative, and transparent pricing."));
        var revResp = await _client.SendAsync(revReq);
        Assert.Equal(HttpStatusCode.Created, revResp.StatusCode);

        var reviews = await _client.GetFromJsonAsync<PagedResult<ReviewDto>>(
            $"/api/v1/reviews?targetType=Provider&targetId={guideId}", JsonOptions);
        Assert.NotNull(reviews);
        Assert.Contains(reviews.Items, r => r.Comment.Contains("transparent pricing"));
    }

    [Fact]
    public async Task RegistrationRequiresEmailConfirmationAndResendDoesNotRevealAccountExistence()
    {
        var email = $"verify-{Guid.NewGuid():N}@example.test";
        var registerResponse = await _client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(
            email, "TravelioPass123", "QA Traveler", "en", true));
        Assert.Equal(HttpStatusCode.Created, registerResponse.StatusCode);
        var registration = await registerResponse.Content.ReadFromJsonAsync<RegistrationResponse>(JsonOptions);
        Assert.NotNull(registration);

        var unverifiedLogin = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "TravelioPass123"));
        Assert.Equal(HttpStatusCode.BadRequest, unverifiedLogin.StatusCode);

        var knownResend = await _client.PostAsJsonAsync(
            "/api/v1/auth/resend-verification",
            new ResendVerificationRequest(email));
        var unknownResend = await _client.PostAsJsonAsync(
            "/api/v1/auth/resend-verification",
            new ResendVerificationRequest($"missing-{Guid.NewGuid():N}@example.test"));
        Assert.Equal(HttpStatusCode.Accepted, knownResend.StatusCode);
        Assert.Equal(knownResend.StatusCode, unknownResend.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(registration.UserId.ToString());
        Assert.NotNull(user);
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var confirmation = await _client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new VerifyEmailRequest(registration.UserId, token));
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        var verifiedLogin = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "TravelioPass123"));
        Assert.Equal(HttpStatusCode.OK, verifiedLogin.StatusCode);
    }

    [Fact]
    public async Task RegisteredTravelerWithNoInquiries_GetSentInquiries_ReturnsEmptyPage()
    {
        var email = $"empty-inquiries-{Guid.NewGuid():N}@example.test";
        var auth = await RegisterAndConfirmAsync(new RegisterRequest(
            email, "TravelioPass123", "QA Traveler", "en", true));

        using var request = CreateAuthRequest(
            HttpMethod.Get,
            "/api/v1/inquiries/sent?page=1&pageSize=20",
            auth.AccessToken!);
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var inquiries = await response.Content.ReadFromJsonAsync<PagedResult<InquiryDto>>(JsonOptions);
        Assert.NotNull(inquiries);
        Assert.Empty(inquiries.Items);
        Assert.Equal(0, inquiries.TotalCount);
    }

    [Fact]
    public async Task DeletedAccount_AccessTokenIsRejectedImmediately()
    {
        var email = $"deleted-account-{Guid.NewGuid():N}@example.test";
        var auth = await RegisterAndConfirmAsync(new RegisterRequest(
            email, "TravelioPass123", "QA Traveler", "en", true));

        using (var getProfile = CreateAuthRequest(HttpMethod.Get, "/api/v1/users/me", auth.AccessToken!))
        {
            Assert.Equal(HttpStatusCode.OK, (await _client.SendAsync(getProfile)).StatusCode);
        }

        using (var deleteProfile = CreateAuthRequest(HttpMethod.Delete, "/api/v1/users/me", auth.AccessToken!))
        {
            Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(deleteProfile)).StatusCode);
        }

        using var requestWithDeletedAccountToken = CreateAuthRequest(
            HttpMethod.Get,
            "/api/v1/users/me",
            auth.AccessToken!);
        var response = await _client.SendAsync(requestWithDeletedAccountToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProviderOnboarding_AcceptsStringEnumMetadataJson_ReturnsCreated()
    {
        var uniqueEmail = $"onboard-stringenum-{Guid.NewGuid():N}@example.com";
        var auth = await RegisterAndConfirmAsync(new RegisterRequest(
            uniqueEmail, "TravelioPass123", "String Enum Candidate", "en", true));

        using var form = new MultipartFormDataContent();
        var meta = JsonSerializer.Serialize(new ProviderOnboardingRequest(
            ProviderType.TourGuide,
            "Amina String Enum Guide",
            "Licensed Luxor heritage specialist.",
            2,
            ["English", "Arabic"],
            ["Karnak", "Valley of the Kings"],
            PriceBasis.PerDay,
            1700m,
            2200m,
            "EGP",
            "Guide Syndicate Card",
            "Available daily",
            "amina.luxor@example.com",
            "+201000000002",
            "Luxor, Egypt",
            "Independent licensed guide",
            null,
            25.6872m,
            32.6396m,
            []), JsonOptions);
        Assert.Contains("\"TourGuide\"", meta);
        Assert.Contains("\"PerDay\"", meta);
        form.Add(new StringContent(meta), "metadataJson");

        var pdfBytes = new byte[] { 0x25, 0x50, 0x44, 0x46, 0x2D, 0x31, 0x2E, 0x34 };
        var fileContent = new ByteArrayContent(pdfBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(fileContent, "evidenceFile", "license.pdf");

        using var onboardReq = CreateAuthRequest(HttpMethod.Post, "/api/v1/providers/onboarding", auth.AccessToken!);
        onboardReq.Content = form;
        var onboardResp = await _client.SendAsync(onboardReq);

        Assert.Equal(HttpStatusCode.Created, onboardResp.StatusCode);
        var created = await onboardResp.Content.ReadFromJsonAsync<GuideDetailDto>(JsonOptions);
        Assert.NotNull(created);
        Assert.Equal(ProviderType.TourGuide, created.ProviderType);
        Assert.Equal(PriceBasis.PerDay, created.PriceBasis);
        Assert.Equal(VerificationStatus.Pending, created.VerificationStatus);
    }

    [Fact]
    public async Task AdminUpdateAttraction_RejectsInvalidCoordinatesAndEmptyTranslations_ReturnsBadRequest()
    {
        var editorToken = await LoginAsync("editor@travelio.demo", "Travelio@Demo123!");
        var list = await _client.GetFromJsonAsync<PagedResult<DestinationListDto>>("/api/v1/attractions", JsonOptions);
        Assert.NotNull(list);
        var target = list.Items[0];

        var invalidUpdate = new UpdateDestinationRequest(
            1, "", [], "", 999m, 999m, 60, null, null, false, null, null,
            ListingStatus.Published, null, []);

        using var req = CreateAuthRequest(HttpMethod.Put, $"/api/v1/admin/attractions/{target.Id}", editorToken);
        req.Content = JsonContent.Create(invalidUpdate);
        var resp = await _client.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);

        var after = await _client.GetFromJsonAsync<DestinationDetailDto>($"/api/v1/attractions/{target.Slug}", JsonOptions);
        Assert.NotNull(after);
        Assert.Equal(target.Latitude, after.Latitude);
        Assert.Equal(target.Longitude, after.Longitude);
        Assert.False(string.IsNullOrWhiteSpace(after.Name));
    }

    [Fact]
    public async Task ExpiredGuestItinerary_ReturnsNotFound_OnGetStopUpdateExportAndShare()
    {
        var guestSession = await (await _client.PostAsync("/api/v1/auth/guest-session", null))
            .Content.ReadFromJsonAsync<GuestSessionResponse>(JsonOptions);
        Assert.NotNull(guestSession);

        var planRequest = new GeneratePlanRequest(
            "cairo-giza", "Giza", null, 1, 2, 1500m, "EGP",
            ["history"], TripPace.Moderate, false, false, null, false, false);

        using var createMsg = new HttpRequestMessage(HttpMethod.Post, "/api/v1/trips/plan")
        {
            Content = JsonContent.Create(planRequest)
        };
        createMsg.Headers.Add("X-Guest-Token", guestSession.GuestToken);
        var createResp = await _client.SendAsync(createMsg);
        Assert.True(createResp.StatusCode == HttpStatusCode.Created,
            $"Expected a created itinerary but received {(int)createResp.StatusCode}: {await createResp.Content.ReadAsStringAsync()}");
        var itinerary = await createResp.Content.ReadFromJsonAsync<ItineraryDto>(JsonOptions);
        Assert.NotNull(itinerary);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TravelioDbContext>();
            var entity = await db.Itineraries.FindAsync(itinerary.Id);
            Assert.NotNull(entity);
            entity.ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }

        using var getMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/itineraries/{itinerary.Id}");
        getMsg.Headers.Add("X-Guest-Token", guestSession.GuestToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(getMsg)).StatusCode);

        using var putMsg = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/itineraries/{itinerary.Id}/stops")
        {
            Content = JsonContent.Create(new UpdateItineraryStopsRequest([]))
        };
        putMsg.Headers.Add("X-Guest-Token", guestSession.GuestToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(putMsg)).StatusCode);

        using var expMsg = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/itineraries/{itinerary.Id}/export");
        expMsg.Headers.Add("X-Guest-Token", guestSession.GuestToken);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.SendAsync(expMsg)).StatusCode);

        var sharedResp = await _client.GetAsync($"/api/v1/itineraries/shared/{itinerary.ShareCode}");
        Assert.Equal(HttpStatusCode.NotFound, sharedResp.StatusCode);
    }

    [Fact]
    public async Task RateLimiting_IsolatesAuthenticatedUsersPerPartition_AndReturns429WithRetryAfter()
    {
        using var limitedFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["RateLimiting:AuthPermitLimit"] = "2",
                    ["RateLimiting:PlanningPermitLimit"] = "2",
                    ["RateLimiting:ReportingPermitLimit"] = "2"
                });
            });
        });

        using var client = limitedFactory.CreateClient();
        var userAToken = await LoginWithClientAsync(client, "traveler@travelio.demo", "Travelio@Demo123!");
        var userBToken = await LoginWithClientAsync(client, "editor@travelio.demo", "Travelio@Demo123!");

        // Exhaust User A's planning quota (2/min) with validation-rejected empty payloads
        for (var i = 0; i < 2; i++)
        {
            using var reqA = CreateAuthRequest(HttpMethod.Post, "/api/v1/trips/plan", userAToken);
            reqA.Content = JsonContent.Create(new { });
            var respA = await client.SendAsync(reqA);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, respA.StatusCode);
        }

        // 3rd request from User A must hit 429 with Retry-After
        using (var throttledReq = CreateAuthRequest(HttpMethod.Post, "/api/v1/trips/plan", userAToken))
        {
            throttledReq.Content = JsonContent.Create(new { });
            var throttledResp = await client.SendAsync(throttledReq);
            Assert.Equal(HttpStatusCode.TooManyRequests, throttledResp.StatusCode);
            Assert.True(throttledResp.Headers.Contains("Retry-After"));
        }

        // User B must NOT be starved by User A's rate-limit exhaustion
        using (var reqB = CreateAuthRequest(HttpMethod.Post, "/api/v1/trips/plan", userBToken))
        {
            reqB.Content = JsonContent.Create(new { });
            var respB = await client.SendAsync(reqB);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, respB.StatusCode);
        }
    }

    private static async Task<string> LoginWithClientAsync(HttpClient client, string email, string password)
    {
        var resp = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        return auth!.AccessToken!;
    }

    private async Task<string> LoginAsync(string email, string password)
    {
        var resp = await _client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        resp.EnsureSuccessStatusCode();
        var auth = await resp.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        return auth!.AccessToken!;
    }

    private async Task<AuthResponse> RegisterAndConfirmAsync(RegisterRequest request)
    {
        var registrationResponse = await _client.PostAsJsonAsync("/api/v1/auth/register", request);
        Assert.Equal(HttpStatusCode.Created, registrationResponse.StatusCode);
        var registration = await registrationResponse.Content.ReadFromJsonAsync<RegistrationResponse>(JsonOptions);
        Assert.NotNull(registration);

        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(registration.UserId.ToString());
        Assert.NotNull(user);
        var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var confirmation = await _client.PostAsJsonAsync(
            "/api/v1/auth/verify-email",
            new VerifyEmailRequest(registration.UserId, token));
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);

        var loginResponse = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(request.Email, request.Password));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>(JsonOptions);
        Assert.NotNull(auth);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));
        return auth;
    }

    private static HttpRequestMessage CreateAuthRequest(HttpMethod method, string url, string token)
    {
        var req = new HttpRequestMessage(method, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return req;
    }

    private static ProviderSubscriptionService CreateSubscriptionService(
        IServiceProvider services,
        IProviderPaymentGateway gateway) =>
        new(
            services.GetRequiredService<IApplicationDbContext>(),
            services.GetRequiredService<ICurrentUserService>(),
            services.GetRequiredService<IDateTimeProvider>(),
            gateway,
            services.GetRequiredService<IAuditLogger>());

    private sealed class ReplayedWebhookGateway(VerifiedPaymentEvent paymentEvent) : IProviderPaymentGateway
    {
        public string Name => "development-simulator";
        public bool IsConfigured => true;

        public Task<PaymentCheckoutResult> CreateCheckoutAsync(
            PaymentCheckoutRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<VerifiedPaymentEvent?> VerifyWebhookAsync(
            ReadOnlyMemory<byte> body,
            IReadOnlyDictionary<string, string> headers,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<VerifiedPaymentEvent?>(paymentEvent);

        public Task<VerifiedPaymentEvent> CreateDevelopmentPaymentEventAsync(
            string providerReference,
            decimal amount,
            string currency,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
