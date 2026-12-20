using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Admin.Announcements;
using Mistgate.Admin.Lookups;
using Mistgate.Admin.Security;
using Mistgate.Config;
using Mistgate.Domain.Admin;

namespace Mistgate.Admin;

/// <summary>
/// The admin services: every *Service class of this assembly (scoped, callable from the API and the UI components),
/// the tokens, the password hasher, cookie authentication with the role policies, the sign-in rate limit, form
/// protection and the OpenAPI document of /admin/api. Registered whether or not the panel is enabled (the local stop path needs them).
/// </summary>
public static class AdminServiceRegistration
{
    public const string OpenApiDocument = "admin";

    public static IServiceCollection AddAdmin(this IServiceCollection services, ServerConfig config)
    {
        var serviceTypes = typeof(AdminServiceRegistration).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.Name.EndsWith("Service"));
        foreach (var serviceType in serviceTypes)
        {
            services.AddScoped(serviceType);
        }

        services.AddSingleton<AdminSetupToken>();
        services.AddSingleton<AdminStopToken>();
        services.AddSingleton<AdminNameIndex>();
        services.AddSingleton<IPasswordHasher<AdminAccount>, PasswordHasher<AdminAccount>>();
        services.AddScoped<AdminCookieEvents>();
        services.AddAntiforgery();
        services.AddHostedService<AdminBootstrapHost>();
        services.AddHostedService<AdminNoticeScheduler>();

        AddAuthentication(services, config);
        AddLoginRateLimit(services, config);

        services.AddOpenApi(OpenApiDocument, options =>
            options.ShouldInclude = description => description.RelativePath?.StartsWith("admin/api") == true);
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

        return services;
    }

    private static void AddAuthentication(IServiceCollection services, ServerConfig config)
    {
        services.AddAuthentication(AdminAuthentication.Scheme)
            .AddCookie(AdminAuthentication.Scheme, options =>
            {
                options.Cookie.Name = AdminAuthentication.CookieName;
                options.Cookie.Path = AdminAuthentication.PathBase;
                options.Cookie.HttpOnly = true;
                options.Cookie.SameSite = SameSiteMode.Strict;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromHours(Math.Max(1, config.Admin.SessionHours));
                options.SlidingExpiration = true;
                // Relative to the panel: its pages run with /admin as the request's path base.
                options.LoginPath = "/login";
                options.AccessDeniedPath = "/denied";
                options.EventsType = typeof(AdminCookieEvents);
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(AdminRoles.ViewerPolicy, policy => policy
                .AddAuthenticationSchemes(AdminAuthentication.Scheme)
                .RequireRole(AdminRoles.Owner, AdminRoles.Gamemaster, AdminRoles.Viewer))
            .AddPolicy(AdminRoles.GamemasterPolicy, policy => policy
                .AddAuthenticationSchemes(AdminAuthentication.Scheme)
                .RequireRole(AdminRoles.Owner, AdminRoles.Gamemaster))
            .AddPolicy(AdminRoles.OwnerPolicy, policy => policy
                .AddAuthenticationSchemes(AdminAuthentication.Scheme)
                .RequireRole(AdminRoles.Owner));
    }

    /// <summary>
    /// Sign-in and setup, and separately the stop path: a fixed number of attempts per client address per minute each
    /// (showing the sign-in pages is not an attempt). The stop path has its own budget, so failed sign-ins from the
    /// same machine never refuse a deploy script's stop.
    /// </summary>
    private static void AddLoginRateLimit(IServiceCollection services, ServerConfig config)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AdminAuthentication.LoginPolicy, context => AttemptPartition(context, config));
            options.AddPolicy(AdminAuthentication.StopPolicy, context => AttemptPartition(context, config));
        });
    }

    private static RateLimitPartition<string> AttemptPartition(HttpContext context, ServerConfig config)
    {
        if (HttpMethods.IsGet(context.Request.Method))
        {
            return RateLimitPartition.GetNoLimiter("read");
        }

        return RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, config.Admin.LoginAttemptsPerMinute),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            });
    }
}
