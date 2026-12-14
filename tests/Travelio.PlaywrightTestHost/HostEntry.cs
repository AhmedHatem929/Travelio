using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Travelio.Infrastructure.Identity;
using Travelio.PlaywrightTestHost;

namespace Travelio.PlaywrightTestHost;

internal static class HostEntry
{
    public static async Task Main(string[] args)
    {
        var factory = new TestApiFactory();
        await factory.InitializeAsync();
        using var apiClient = factory.CreateClient();

        var builder = WebApplication.CreateBuilder(args);
        builder.WebHost.UseUrls("http://127.0.0.1:5001");
        var app = builder.Build();
        app.MapGet("/_test/health", () => Results.Text("healthy"));
        app.MapGet("/_test/email-verification/{userId:guid}", async (Guid userId) =>
        {
            using var scope = factory.Services.CreateScope();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = await userManager.FindByIdAsync(userId.ToString());
            if (user is null)
            {
                return Results.NotFound();
            }

            var token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            return Results.Ok(new { token });
        });
        app.Map("/{**path}", ProxyRequestAsync);

        try
        {
            await app.RunAsync();
        }
        finally
        {
            await app.DisposeAsync();
            await factory.DisposeAsync();
        }

        async Task ProxyRequestAsync(HttpContext context)
        {
            if (!context.Request.Path.StartsWithSegments("/api"))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            var pathAndQuery = $"{context.Request.Path}{context.Request.QueryString}";
            using var outgoing = new HttpRequestMessage(
                new HttpMethod(context.Request.Method),
                pathAndQuery)
            {
                Version = HttpVersion.Version11,
                VersionPolicy = HttpVersionPolicy.RequestVersionOrLower
            };

            if (context.Request.ContentLength is > 0)
            {
                outgoing.Content = new StreamContent(context.Request.Body);
            }

            foreach (var header in context.Request.Headers)
            {
                if (header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase) ||
                    header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase) ||
                    header.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (!outgoing.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray()))
                {
                    outgoing.Content?.Headers.TryAddWithoutValidation(header.Key, header.Value.ToArray());
                }
            }

            using var response = await apiClient.SendAsync(
                outgoing,
                HttpCompletionOption.ResponseHeadersRead,
                context.RequestAborted);

            context.Response.StatusCode = (int)response.StatusCode;
            foreach (var header in response.Headers)
            {
                context.Response.Headers[header.Key] = header.Value.ToArray();
            }

            foreach (var header in response.Content.Headers)
            {
                context.Response.Headers[header.Key] = header.Value.ToArray();
            }

            context.Response.Headers.Remove("transfer-encoding");
            await response.Content.CopyToAsync(context.Response.Body, context.RequestAborted);
        }
    }
}
