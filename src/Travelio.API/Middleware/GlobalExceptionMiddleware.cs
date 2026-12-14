using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Travelio.Domain.Exceptions;

namespace Travelio.API.Middleware;

public sealed class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (AppValidationException ex)
        {
            _logger.LogInformation("Validation failed for {Path}: {Message}", context.Request.Path, ex.Message);
            var problem = new ValidationProblemDetails(ex.Errors.ToDictionary(k => k.Key, v => v.Value))
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Validation Error",
                Detail = ex.Message,
                Instance = context.Request.Path
            };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, problem);
        }
        catch (TravelioException ex)
        {
            _logger.LogInformation("Handled domain exception ({StatusCode}) at {Path}: {Message}",
                ex.StatusCode, context.Request.Path, ex.Message);
            var problem = new ProblemDetails
            {
                Status = ex.StatusCode,
                Title = ex.GetType().Name.Replace("Exception", string.Empty),
                Detail = ex.Message,
                Instance = context.Request.Path
            };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            await WriteProblemAsync(context, ex.StatusCode, problem);
        }
        catch (Exception ex)
        {
            // Never expose keys, stack traces, or private data in API error responses (SRS 4.3, NFR-005)
            _logger.LogError(ex, "Unhandled server error at {Path} (TraceId: {TraceId})",
                context.Request.Path, context.TraceIdentifier);

            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Internal Server Error",
                Detail = "An unexpected error occurred while processing your request.",
                Instance = context.Request.Path
            };
            problem.Extensions["traceId"] = context.TraceIdentifier;
            await WriteProblemAsync(context, StatusCodes.Status500InternalServerError, problem);
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int statusCode, object problem)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem));
    }
}

public sealed class SecurityHeadersMiddleware
{
    private readonly RequestDelegate _next;

    public SecurityHeadersMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        await _next(context);
    }
}
