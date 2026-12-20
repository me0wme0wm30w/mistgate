using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// The in-memory test host has no client address: every request comes from 127.0.0.1, or from the address in the
/// <see cref="Header"/> request header, so the loopback rules can be tested.
/// </summary>
public sealed class RemoteAddressStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Remote-Address";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
    {
        return app =>
        {
            app.Use((context, nextMiddleware) =>
            {
                context.Connection.RemoteIpAddress = context.Request.Headers.TryGetValue(Header, out var address)
                    ? IPAddress.Parse(address.ToString())
                    : IPAddress.Loopback;

                return nextMiddleware(context);
            });

            next(app);
        };
    }
}
