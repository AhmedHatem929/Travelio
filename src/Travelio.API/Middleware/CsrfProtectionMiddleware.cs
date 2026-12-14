using Microsoft.AspNetCore.Antiforgery;
using Microsoft.Extensions.Options;
using Travelio.API.Services;

namespace Travelio.API.Middleware;

public sealed class CsrfProtectionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly IAntiforgery _antiforgery;
    private readonly AuthCookieOptions _options;

    public CsrfProtectionMiddleware(
        RequestDelegate next,
        IAntiforgery antiforgery,
        IOptions<AuthCookieOptions> options)
    {
        _next = next;
        _antiforgery = antiforgery;
        _options = options.Value;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!_options.UseHttpOnlyCookies ||
            !context.Request.Path.StartsWithSegments("/api") ||
            context.Request.Path.Equals("/api/v1/provider-subscriptions/webhook", StringComparison.OrdinalIgnoreCase) &&
                HttpMethods.IsPost(context.Request.Method) ||
            HttpMethods.IsGet(context.Request.Method) ||
            HttpMethods.IsHead(context.Request.Method) ||
            HttpMethods.IsOptions(context.Request.Method) ||
            HttpMethods.IsTrace(context.Request.Method))
        {
            await _next(context);
            return;
        }

        try
        {
            await _antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(new
            {
                type = "about:blank",
                title = "Invalid anti-forgery token",
                status = StatusCodes.Status400BadRequest,
                detail = "A valid anti-forgery token is required for this request."
            });
            return;
        }

        await _next(context);
    }
}
