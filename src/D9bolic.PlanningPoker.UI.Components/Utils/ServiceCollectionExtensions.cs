using Microsoft.AspNetCore.Components;
using D9bolic.Identity.Client.Middleware;
using D9bolic.PlanningPoker.API.Client;
using D9bolic.PlanningPoker.UI.Blazor.Client.Configuration;
using D9bolic.PlanningPoker.UI.Blazor.Client.Services;
using Microsoft.Extensions.DependencyInjection;
using MudBlazor.Services;
using Radzen;
using IPlanningPokerApiSettings = D9bolic.PlanningPoker.API.Client.IApiSettings;
using PlanningPokerApiSettings = D9bolic.PlanningPoker.API.Client.ApiSettings;

namespace D9bolic.PlanningPoker.UI.Blazor.Client.Utils;

/// <summary>
/// DI registration entry point for embedding the Planning Poker UI (pages, components,
/// SignalR hub client, and PlanningPoker API client) into a Blazor host — the standalone
/// <c>D9bolic.PlanningPoker.UI.Blazor</c> Server/Client host, or another Blazor product
/// (e.g. Scope UI) that wants Planning Poker embedded rather than linked.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers every service the Planning Poker UI components need: MudBlazor/Radzen
    /// rendering services, the domain services (<see cref="ITicketService"/>,
    /// <see cref="ITShirtSizeService"/>), the SignalR hub client
    /// (<see cref="IPlanningPokerHubService"/>), the runner-side save flow
    /// (<see cref="IEstimationSessionCoordinator"/>, <see cref="ISessionCompletionClient"/>),
    /// a default <see cref="IHubAccessTokenProvider"/>
    /// (<see cref="BrowserHubAccessTokenProvider"/> — override this registration for
    /// InteractiveServer/SSR hosts, see remarks), the <see cref="IPlanningPokerApiConfiguration"/>
    /// implementation, and the <see cref="ID9bolicPlanningPokerAPIClient"/>.
    /// </summary>
    /// <remarks>
    /// Prerequisites for the embedding host:
    /// <list type="bullet">
    ///   <item>Config keys <c>API:URL:PlanningPoker</c> (local PlanningPoker REST API) and
    ///   <c>API:URL:PlanningPokerHub</c> (voting hub origin on the VM; empty = same origin) must resolve via
    ///   <see cref="D9bolic.Generator.Configuration.Sources.AppSettings.AppSettingAttribute"/>
    ///   source generation (<see cref="IPlanningPokerApiConfiguration"/>).</item>
    ///   <item>A <see cref="BrowserTokenMiddleware"/> registration must already exist in the
    ///   container (provided by <c>D9bolic.Identity.Client</c>'s browser-token-auth setup) —
    ///   required by the transient <see cref="ID9bolicPlanningPokerAPIClient"/> factory above.</item>
    ///   <item>The <see cref="BrowserHubAccessTokenProvider"/> registered here works for WASM clients
    ///   and hosts that serve same-origin API endpoints. Server circuits that use HttpContext for
    ///   token access must register their own <see cref="IHubAccessTokenProvider"/> override.</item>
    /// </list>
    /// </remarks>
    public static IServiceCollection AddPlanningPokerUiComponents(this IServiceCollection services)
    {
        services.AddMudServices();
        services.AddScoped<DialogService>();
        services.AddScoped<NotificationService>();
        services.AddScoped<TooltipService>();
        services.AddScoped<ContextMenuService>();

        // Domain services
        services.AddScoped<ITicketService, TicketService>();
        services.AddScoped<ITShirtSizeService, TShirtSizeService>();

        // SignalR hub service — Scoped so each WASM circuit owns one connection.
        services.AddScoped<IPlanningPokerHubService, PlanningPokerHubService>();

        services.AddScoped<IHubAccessTokenProvider, BrowserHubAccessTokenProvider>();

        services.AddScoped<ISessionCompletionClient, SessionCompletionClient>();
        services.AddScoped<IEstimationSessionCoordinator, EstimationSessionCoordinator>();

        // Configuration
        services.AddSingleton<IPlanningPokerApiConfiguration, IPlanningPokerApiConfigurationImplementation>();

        // PlanningPoker API client with BrowserTokenMiddleware — Transient because Pipeline.Add mutates
        // IMiddleware.Next; a shared instance would leak the last registered ApiCallMiddleware.
        services.AddTransient<ID9bolicPlanningPokerAPIClient>(ctx =>
        {
            var settings = ctx.GetRequiredService<IPlanningPokerApiSettings>();
            var middleware = ctx.GetRequiredService<BrowserTokenMiddleware>();
            return new D9bolicPlanningPokerAPIClient(options =>
            {
                options.HttpClient = settings.HttpClient;
                options.ContentType = settings.ContentType;
                options.Pipeline.Add(middleware);
            });
        });

        services.AddScoped<IPlanningPokerApiSettings>(ctx =>
        {
            var configProvider = ctx.GetRequiredService<IPlanningPokerApiConfiguration>();
            var address = configProvider.ApiUrl;

            if (address.StartsWith('/'))
            {
                address = ctx.GetRequiredService<NavigationManager>().ToAbsoluteUri(address).ToString();
            }

            // On the server (SSR/InteractiveServer) .NET's HttpClient validates the TLS cert.
            // Our internal services use a self-signed cert, so we bypass validation there.
            // In the browser (WASM) the browser's own TLS stack handles cert validation.
            HttpClient planningPokerHttpClient = OperatingSystem.IsBrowser()
                ? new HttpClient { BaseAddress = new Uri(address) }
                : new HttpClient(new HttpClientHandler
                {
                    ServerCertificateCustomValidationCallback =
                        HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                }) { BaseAddress = new Uri(address) };

            return new PlanningPokerApiSettings
            {
                HttpClient = planningPokerHttpClient,
            };
        });

        return services;
    }
}
