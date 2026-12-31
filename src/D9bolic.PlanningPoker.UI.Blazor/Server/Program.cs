using D9bolic.PlanningPoker.UI.Blazor.Server.Proxy;
using D9bolic.Identity.Client.Extensions;
using D9bolic.Identity.Client.Middleware;
using D9bolic.Logging;
using D9bolic.PlanningPoker.API.Client;
using D9bolic.PlanningPoker.UI.Blazor.Client.Shared;
using D9bolic.PlanningPoker.UI.Blazor.Client.Utils;
using D9bolic.PlanningPoker.UI.Blazor.Server.Components;
using D9bolic.PlanningPoker.UI.Blazor.Server.Configuration;
using IPlanningPokerApiSettings = D9bolic.PlanningPoker.API.Client.IApiSettings;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Hosting.WindowsServices;
using Serilog;

D9bolicLoggingExtensions.InitBootstrapLogger();

try
{
    var applicationOptions = new WebApplicationOptions
    {
        Args = args,
        ContentRootPath = WindowsServiceHelpers.IsWindowsService() ? AppContext.BaseDirectory : default
    };

    var builder = WebApplication.CreateBuilder(applicationOptions);
    builder.Host.UseWindowsService();
    builder.Host.UseSystemd();
    builder.Host.UseD9bolicLogging();

    var authConfig = new IPlanningPokerUiAuthConfigImplementation();

    // Auth: cookie as default scheme + OpenIdConnect auth-code + PKCE
    builder.Services.AddD9bolicUserContextAuth(auth => auth
        .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
        {
            options.Authority = authConfig.Authority;
            options.ClientId = "planningpoker.ui";
            options.ClientSecret = authConfig.ClientSecret;
            options.ResponseType = "code";
            options.UsePkce = true;
            options.SaveTokens = true;
            // Disabled — Identity returns 404 on /connect/userinfo unless [Authorize]
            // accepts the Bearer; sub/name/email/role already arrive in the id_token.
            options.GetClaimsFromUserInfoEndpoint = false;
            options.Scope.Clear();
            options.Scope.Add("openid");
            options.Scope.Add("profile");
            options.Scope.Add("email");
            options.Scope.Add("planningpoker.api");
            options.RequireHttpsMetadata = false;
            options.CallbackPath = "/signin-oidc";
            options.SignedOutCallbackPath = "/signout-callback-oidc";

            // SameSite=None+Secure required for cross-site form_post callback:
            // Identity (VM:7000) → UI Server (localhost or VM on different port).
            // Without None the browser drops the correlation cookie on the POST redirect.
            options.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.NonceCookie.SameSite = SameSiteMode.None;
            options.NonceCookie.Expiration = TimeSpan.FromMinutes(5);
            options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
            options.CorrelationCookie.SameSite = SameSiteMode.None;
            options.CorrelationCookie.Expiration = TimeSpan.FromMinutes(5);

            // Accept self-signed cert during back-channel discovery and token exchange.
            options.BackchannelHttpHandler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };
        }));

    // Force OIDC challenge for any unauthenticated request:
    // anonymous → 302 /connect/authorize → login form → /signin-oidc → original page.
    builder.Services.PostConfigure<AuthenticationOptions>(options =>
    {
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
        options.DefaultSignOutScheme = OpenIdConnectDefaults.AuthenticationScheme;
    });

    builder.Services.AddAuthorization(options =>
    {
        options.FallbackPolicy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .Build();
    });
    builder.Services.AddCascadingAuthenticationState();

    // Add services to the container.
    builder.Services
        .AddRazorComponents()
        .AddInteractiveWebAssemblyComponents()
        .AddAuthenticationStateSerialization(options => options.SerializeAllClaims = true);

    builder.Services.AddScoped(sp => new HttpClient
    {
    });

    builder.Services.AddPlanningPokerUiComponents();
    builder.Services.AddD9bolicBrowserTokenAuth();

    builder.Services.AddTransient<ID9bolicPlanningPokerAPIClient>(ctx =>
    {
        var config = ctx.GetRequiredService<IPlanningPokerApiSettings>();
        return new D9bolicPlanningPokerAPIClient(options =>
        {
            options.HttpClient = config.HttpClient.WrapWithLoggingHandler();
            options.ContentType = config.ContentType;
            options.Pipeline.Add(ctx.GetRequiredService<UserContextTokenMiddleware>());
        });
    });

    builder.Services.AddD9bolicApiReverseProxy(builder.Configuration);

    var app = builder.Build();

    // Configure the HTTP request pipeline.
    if (app.Environment.IsDevelopment())
    {
        app.UseWebAssemblyDebugging();
    }
    else
    {
        app.UseExceptionHandler("/Error", createScopeForErrors: true);
    }

    // Static assets must precede UseAuthorization so the FallbackPolicy doesn't
    // 302 them to Identity. .AllowAnonymous() on the endpoint bypasses the policy.
    app.MapStaticAssets().AllowAnonymous();
    app.UseStaticFiles();
    app.UseAntiforgery();

    app.UseAuthentication();
    app.UseAuthorization();

    // OIDC challenge endpoint — RedirectToLogin component navigates here, we issue 302 to Identity.
    app.MapGet("/login", (HttpContext ctx, string? returnUrl) =>
    {
        var redirect = string.IsNullOrEmpty(returnUrl) ? "/" : returnUrl;
        return Results.Challenge(
            new AuthenticationProperties { RedirectUri = redirect },
            [OpenIdConnectDefaults.AuthenticationScheme]);
    });

    // Logout: SignOut from cookie + OIDC end_session.
    app.MapPost("/logout", async (HttpContext ctx) =>
    {
        await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Results.SignOut(
            new AuthenticationProperties { RedirectUri = "/" },
            [OpenIdConnectDefaults.AuthenticationScheme]);
    }).RequireAuthorization();

    // Token relay for WASM clients on this UI's origin.
    // WASM in browser fetches GET /api/auth/token same-origin, gets the
    // access_token from the cookie auth ticket, attaches Bearer to API calls.
    app.MapGet("/api/auth/token", async (HttpContext ctx) =>
    {
        if (ctx.User.Identity?.IsAuthenticated != true)
            return Results.Unauthorized();

        var accessToken = await ctx.GetTokenAsync("access_token");
        if (string.IsNullOrEmpty(accessToken))
            return Results.Unauthorized();

        var expiresAtRaw = await ctx.GetTokenAsync("expires_at");
        var expiresIn = 1800; // default 30 min
        if (DateTimeOffset.TryParse(expiresAtRaw, out var expiresAt))
        {
            var seconds = (int)(expiresAt - DateTimeOffset.UtcNow).TotalSeconds;
            if (seconds > 0) expiresIn = seconds;
        }

        return Results.Ok(new { access_token = accessToken, expires_in = expiresIn });
    }).RequireAuthorization();

    app.MapReverseProxy();

    app.MapRazorComponents<App>()
        .AddInteractiveWebAssemblyRenderMode()
        .AddAdditionalAssemblies(typeof(MainLayout).Assembly, typeof(D9bolic.PlanningPoker.UI.Blazor.Client.Pages.Index).Assembly);

    app.Run();
}
catch (Exception ex) when (ex is not HostAbortedException)
{
    Log.Fatal(ex, "Host terminated unexpectedly");
}
finally
{
    Log.CloseAndFlush();
}
