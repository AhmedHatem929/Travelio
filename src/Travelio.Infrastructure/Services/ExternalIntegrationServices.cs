using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Travelio.Application.Common.Interfaces;
using Travelio.Domain.Enums;

namespace Travelio.Infrastructure.Services;

public sealed class SystemDateTimeProvider : IDateTimeProvider
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}

public sealed class AiPlannerOptions
{
    public const string SectionName = "AiPlanner";
    public bool Enabled { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-4o-mini";
    public int TimeoutSeconds { get; set; } = 6;
}

public sealed class GroundedOpenAiCompatiblePlannerService : IAiPlannerService
{
    private readonly HttpClient _http;
    private readonly AiPlannerOptions _options;
    private readonly ILogger<GroundedOpenAiCompatiblePlannerService> _logger;

    public GroundedOpenAiCompatiblePlannerService(
        HttpClient http,
        IOptions<AiPlannerOptions> options,
        ILogger<GroundedOpenAiCompatiblePlannerService> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<AiPlanningOutput> SuggestItineraryAsync(
        AiPlanningInput input,
        CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled ||
            string.IsNullOrWhiteSpace(_options.Endpoint) ||
            string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            return new AiPlanningOutput(
                false,
                false,
                null,
                null,
                [],
                "AI integration is not configured (missing endpoint or API key); deterministic fallback active.");
        }

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 2, 9)));

        try
        {
            var systemPrompt =
                "You are a grounded Egyptian tourism planner. You MUST ONLY select stops from the provided ApprovedCandidates list using exact EntityId and StopType. " +
                "NEVER invent prices, opening hours, or official URLs. Return JSON: { \"planningSummary\": string, \"stops\": [ { \"entityId\": guid, \"stopType\": string, \"dayNumber\": int, \"orderIndex\": int, \"rationale\": string } ] }.";

            var payload = new
            {
                model = _options.Model,
                response_format = new { type = "json_object" },
                messages = new object[]
                {
                    new { role = "system", content = systemPrompt },
                    new { role = "user", content = JsonSerializer.Serialize(input) }
                }
            };

            using var req = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint);
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
            req.Content = JsonContent.Create(payload);

            using var resp = await _http.SendAsync(req, cts.Token);
            if (!resp.IsSuccessStatusCode)
            {
                return new AiPlanningOutput(false, false, _options.Model, null, [],
                    $"AI provider returned HTTP {(int)resp.StatusCode}; deterministic fallback active.");
            }

            var rawJson = await resp.Content.ReadAsStringAsync(cts.Token);
            using var doc = JsonDocument.Parse(rawJson);
            var content = doc.RootElement
                .GetProperty("choices")[0]
                .GetProperty("message")
                .GetProperty("content")
                .GetString();

            if (string.IsNullOrWhiteSpace(content))
            {
                return new AiPlanningOutput(false, false, _options.Model, null, [],
                    "AI returned empty content; deterministic fallback active.");
            }

            using var inner = JsonDocument.Parse(content);
            var summary = inner.RootElement.TryGetProperty("planningSummary", out var sumEl) ? sumEl.GetString() : null;
            var stops = new List<AiPlannedStopSuggestion>();

            if (inner.RootElement.TryGetProperty("stops", out var stopsEl) && stopsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in stopsEl.EnumerateArray())
                {
                    if (item.TryGetProperty("entityId", out var idEl) &&
                        Guid.TryParse(idEl.GetString(), out var eid) &&
                        item.TryGetProperty("stopType", out var typeEl) &&
                        Enum.TryParse<ItineraryStopType>(typeEl.GetString(), true, out var st) &&
                        item.TryGetProperty("dayNumber", out var dayEl) &&
                        item.TryGetProperty("orderIndex", out var ordEl))
                    {
                        var rationale = item.TryGetProperty("rationale", out var ratEl) ? ratEl.GetString() ?? "" : "";
                        stops.Add(new AiPlannedStopSuggestion(eid, st, dayEl.GetInt32(), ordEl.GetInt32(), rationale));
                    }
                }
            }

            return new AiPlanningOutput(true, false, _options.Model, summary, stops, null);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "AI planner request failed or timed out.");
            return new AiPlanningOutput(false, false, _options.Model, null, [],
                "AI request failed or timed out; deterministic fallback active.");
        }
    }
}

public sealed class MapServiceOptions
{
    public const string SectionName = "MapService";
    public bool Enabled { get; set; }
    public string RoutingEndpoint { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 3;
}

public sealed class MapGeocodingService : IMapGeocodingService
{
    private readonly HttpClient _http;
    private readonly MapServiceOptions _options;

    public MapGeocodingService(HttpClient http, IOptions<MapServiceOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public async Task<GeoDistanceResult> EstimateDistanceAsync(
        decimal fromLat,
        decimal fromLon,
        decimal toLat,
        decimal toLon,
        CancellationToken cancellationToken = default)
    {
        if (_options.Enabled && !string.IsNullOrWhiteSpace(_options.RoutingEndpoint))
        {
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 1, 5)));
                var url = $"{_options.RoutingEndpoint.TrimEnd('/')}/{fromLon},{fromLat};{toLon},{toLat}?overview=false";
                using var resp = await _http.GetAsync(url, cts.Token);
                if (resp.IsSuccessStatusCode)
                {
                    var json = await resp.Content.ReadAsStringAsync(cts.Token);
                    using var doc = JsonDocument.Parse(json);
                    if (doc.RootElement.TryGetProperty("routes", out var routes) && routes.GetArrayLength() > 0)
                    {
                        var meters = routes[0].GetProperty("distance").GetDouble();
                        return new GeoDistanceResult(Math.Round(meters / 1000.0, 2), true, null);
                    }
                }
            }
            catch
            {
                // Graceful fallback to local Haversine calculation per NFR-003
            }
        }

        var km = ComputeHaversineKm((double)fromLat, (double)fromLon, (double)toLat, (double)toLon);
        return new GeoDistanceResult(km, false, "Local Haversine distance fallback used.");
    }

    private static double ComputeHaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0;
        var dLat = ToRad(lat2 - lat1);
        var dLon = ToRad(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(R * c, 2);
    }

    private static double ToRad(double deg) => deg * Math.PI / 180.0;
}

public sealed class EmailOptions
{
    public const string SectionName = "Email";
    public bool Enabled { get; set; }
    public string SmtpHost { get; set; } = string.Empty;
    public int SmtpPort { get; set; } = 587;
    public string FromAddress { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool UseSsl { get; set; } = true;
}

public sealed class SmtpEmailService : IEmailService
{
    private readonly EmailOptions _options;
    private readonly ILogger<SmtpEmailService> _logger;

    public SmtpEmailService(IOptions<EmailOptions> options, ILogger<SmtpEmailService> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<EmailDeliveryStatus> SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        if (!_options.Enabled || string.IsNullOrWhiteSpace(_options.SmtpHost) || string.IsNullOrWhiteSpace(_options.FromAddress))
        {
            _logger.LogInformation("Email delivery skipped (SMTP not configured) for {Recipient}.", message.ToEmail);
            return EmailDeliveryStatus.SkippedNotConfigured;
        }

        try
        {
            using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
            {
                EnableSsl = _options.UseSsl,
                Credentials = string.IsNullOrWhiteSpace(_options.Username)
                    ? CredentialCache.DefaultNetworkCredentials
                    : new NetworkCredential(_options.Username, _options.Password)
            };

            using var mail = new MailMessage(_options.FromAddress, message.ToEmail, message.Subject, message.BodyText);
            await client.SendMailAsync(mail, cancellationToken);
            return EmailDeliveryStatus.Sent;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SMTP email delivery failed for {Recipient}; returning fallback status.", message.ToEmail);
            return EmailDeliveryStatus.FailedFallback;
        }
    }
}

public sealed class EvidenceStorageOptions
{
    public const string SectionName = "EvidenceStorage";
    public string RootPath { get; set; } = "App_Data/Evidence";
}

public sealed class LocalEncryptedEvidenceStorageService : IEvidenceStorageService
{
    private readonly string _rootPath;
    private readonly IDataProtector _protector;

    public LocalEncryptedEvidenceStorageService(
        IOptions<EvidenceStorageOptions> options,
        IDataProtectionProvider dataProtectionProvider)
    {
        _rootPath = Path.GetFullPath(options.Value.RootPath);
        _protector = dataProtectionProvider.CreateProtector("Travelio.ProviderEvidence.v1");
    }

    public async Task<StoredEvidenceResult> SaveEncryptedAsync(
        Stream content,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(_rootPath);
        var safeExt = Path.GetExtension(originalFileName);
        var storageKey = $"{Guid.NewGuid():N}{safeExt}.enc";
        var fullPath = Path.Combine(_rootPath, storageKey);

        using var ms = new MemoryStream();
        await content.CopyToAsync(ms, cancellationToken);
        var encrypted = _protector.Protect(ms.ToArray());

        await File.WriteAllBytesAsync(fullPath, encrypted, cancellationToken);
        return new StoredEvidenceResult(storageKey, Path.GetFileName(originalFileName), contentType);
    }

    public async Task<(Stream Content, string ContentType, string FileName)> OpenDecryptedAsync(
        string storageKey,
        string originalFileName,
        string contentType,
        CancellationToken cancellationToken = default)
    {
        var safeKey = Path.GetFileName(storageKey);
        var fullPath = Path.Combine(_rootPath, safeKey);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException("Verification evidence file was not found.", safeKey);
        }

        var encrypted = await File.ReadAllBytesAsync(fullPath, cancellationToken);
        var plain = _protector.Unprotect(encrypted);
        return (new MemoryStream(plain), contentType, originalFileName);
    }
}
