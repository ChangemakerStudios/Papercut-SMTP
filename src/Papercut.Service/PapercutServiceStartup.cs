// Papercut
// 
// Copyright © 2008 - 2012 Ken Robertson
// Copyright © 2013 - 2025 Jaben Cargman
// 
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// 
// http://www.apache.org/licenses/LICENSE-2.0
// 
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.


namespace Papercut.Service;

using Application.Messages;

using Infrastructure.Hosting;
using Infrastructure.MessageWatching;
using Infrastructure.Servers;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

using Application.Mcp;

using Rules;

using Papercut.Core.Domain.Network;
using Papercut.Service.Domain;
using Papercut.Service.Infrastructure.Configuration;

internal class PapercutServiceStartup
{
    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddLogging();
        services.AddMemoryCache();

        services.AddMvc().AddControllersAsServices();

        services.AddHttpContextAccessor();

        services.AddCors();

        // Add SignalR
        services.AddSignalR();

        services.Configure<SmtpServerOptions>(configuration.GetSection("SmtpServer"));

        services.AddSingleton<McpEndpointState>();

        services
            .AddMcpServer()
            .WithHttpTransport()
            .WithToolsFromAssembly();

        // hosted services
        services.AddHostedService<PapercutServerHostedService>();
        services.AddHostedService<MessageWatcherHostedService>();
        services.AddHostedService<MessageIndexHostedService>();
        services.AddHostedService<ParentProcessWatcher>();
    }

    IEnumerable<Module> GetModules()
    {
        yield return new PapercutCoreModule();
        yield return new PapercutMessageModule();
        yield return new PapercutRuleModule();
        yield return new PapercutSmtpModule();

        yield return new PapercutServiceModule();
    }

    [UsedImplicitly]
    public void ConfigureContainer(ContainerBuilder builder)
    {
        foreach (var module in GetModules())
        {
            builder.RegisterModule(module);
        }
    }

    public void Configure(WebApplication app)
    {
        var pathPrefix = GetHttpPathPrefix(app);

        // Emails load remote images and links: never tell those servers which
        // message was open (the URL carries its id), and never let a browser
        // guess a content type other than the one sent.
        app.Use(
            (context, next) =>
            {
                context.Response.Headers["Referrer-Policy"] = "no-referrer";
                context.Response.Headers.XContentTypeOptions = "nosniff";
                return next();
            });

        if (!string.IsNullOrEmpty(pathPrefix))
        {
            Log.Information("Serving HTTP under path prefix {HttpPathPrefix}", pathPrefix);

            app.UsePathBase(pathPrefix);

            // redirect the bare prefix ("/webmail") to "/webmail/" so the web UI's
            // relative asset and api urls resolve against the prefix
            app.Use(
                async (context, next) =>
                {
                    if (context.Request.PathBase.HasValue && !context.Request.Path.HasValue)
                    {
                        context.Response.Redirect(context.Request.PathBase + "/");
                        return;
                    }

                    await next();
                });
        }

        var allowedOrigins = CrossOriginPolicy.ParseAllowedOrigins(
            app.Services.GetRequiredService<ISettingStore>().Get(
                CrossOriginPolicy.AllowedOriginsSettingKey,
                app.Configuration[CrossOriginPolicy.AllowedOriginsSettingKey]));

        // CORS only stops a page reading a response: the request still runs, and WebSockets
        // ignore CORS altogether. This stops them all, for the API, MCP and the hub.
        app.Use(
            async (context, next) =>
            {
                var request = context.Request;

                if (!CrossOriginPolicy.IsAllowedHost(request.Host.Value, allowedOrigins))
                {
                    Log.Warning(
                        "Blocked {Method} {Path} for host {Host}. To allow this name, add its URL to {SettingKey}",
                        request.Method,
                        request.Path.Value,
                        request.Host.Value,
                        CrossOriginPolicy.AllowedOriginsSettingKey);

                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "text/plain; charset=utf-8";

                    await context.Response.WriteAsync(
                        $"Papercut doesn't answer to this host name. To allow it, add its URL to {CrossOriginPolicy.AllowedOriginsSettingKey} and restart.");

                    return;
                }

                var origin = request.Headers.Origin.ToString();

                if (CrossOriginPolicy.IsAllowed(origin, request.Host.Value, request.Headers["X-Forwarded-Host"].ToString(), allowedOrigins))
                {
                    await next();
                    return;
                }

                Log.Warning(
                    "Blocked {Method} {Path} from {Origin}. To allow this site, add it to {SettingKey}",
                    request.Method,
                    request.Path.Value,
                    origin,
                    CrossOriginPolicy.AllowedOriginsSettingKey);

                context.Response.StatusCode = StatusCodes.Status403Forbidden;
            });

        app.UseRouting();

        if (allowedOrigins.Length > 0)
        {
            app.UseCors(
                c =>
                {
                    if (allowedOrigins.Contains(CrossOriginPolicy.AnyOrigin)) c.AllowAnyOrigin();
                    else c.WithOrigins(allowedOrigins);

                    c.AllowAnyHeader();
                    c.AllowAnyMethod();
                });
        }

        // Request traffic is background noise for a mail viewer: a single click
        // fetches the ref, the detail and the rendered body, so logging each one
        // at INF buried the events people actually open the log for (messages
        // received, rules run, failures). Successful requests go to DBG, where
        // the Log view's level picker can still bring them back.
        app.UseSerilogRequestLogging(
            options => options.GetLevel = (httpContext, _, ex) =>
            {
                if (ex != null || httpContext.Response.StatusCode >= 500)
                    return Serilog.Events.LogEventLevel.Error;

                if (httpContext.Response.StatusCode >= 400)
                    return Serilog.Events.LogEventLevel.Warning;

                // the web Log view polls this endpoint; even at DBG its own
                // tailing would crowd out everything else
                if (httpContext.Request.Path.StartsWithSegments("/api/logs"))
                    return Serilog.Events.LogEventLevel.Verbose;

                return Serilog.Events.LogEventLevel.Debug;
            });

        var mcpEnabled = McpServerSettings.IsEnabled(
            app.Services.GetRequiredService<ISettingStore>(),
            app.Configuration);

        app.Services.GetRequiredService<McpEndpointState>().IsMapped = mcpEnabled;

        if (mcpEnabled)
        {
            Log.Information(
                "MCP server is enabled -- serving MCP endpoint at {McpEndpointPath}",
                $"{pathPrefix}{McpServerSettings.EndpointPath}");
        }
        else
        {
            Log.Information(
                "MCP server is disabled (set {McpEnabledSettingKey} to true to enable)",
                McpServerSettings.EnabledSettingKey);
        }

        app.UseEndpoints(
            s =>
            {
                s.MapControllers();
                s.MapHub<MessagesHub>("/hubs/messages");

                if (mcpEnabled)
                {
                    s.MapMcp(McpServerSettings.EndpointPath);
                }
            });
    }

    private static string GetHttpPathPrefix(WebApplication app)
    {
        var settingStore = app.Services.GetRequiredService<ISettingStore>();
        var pathPrefix = settingStore.Get("HttpPathPrefix", app.Configuration["HttpPathPrefix"]);

        if (string.IsNullOrWhiteSpace(pathPrefix)) return string.Empty;

        pathPrefix = "/" + pathPrefix.Trim().Trim('/');

        return pathPrefix == "/" ? string.Empty : pathPrefix;
    }
}