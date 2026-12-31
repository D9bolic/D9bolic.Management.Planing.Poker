using D9bolic.EntityFramework.DbContextScope.Implementations;
using D9bolic.EntityFramework.DbContextScope.Interfaces;
using D9bolic.Identity.Client.Extensions;
using D9bolic.Logging;
using D9bolic.PlanningPoker.API.Business;
using D9bolic.PlanningPoker.API.Configuration;
using D9bolic.PlanningPoker.API.DataAccess;
using D9bolic.PlanningPoker.API.Hub;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting.WindowsServices;
using Serilog;
using Unchase.Swashbuckle.AspNetCore.Extensions.Extensions;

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

    // Use builder.Configuration so the full chain applies:
    // appsettings.json → appsettings.{Environment}.json → env vars → command-line.
    // Previously a standalone ConfigurationBuilder loaded only appsettings.json,
    // which left ConnectionStrings:DefaultConnection empty in non-Default environments.
    builder.Services.AddDbContext<PlanningPokerDbContext>(
        options => options.UseSqlServer(builder.Configuration.GetValue<string>("ConnectionStrings:DefaultConnection")));
    builder.Services.AddSingleton<D9bolic.EntityFramework.DbContextScope.Interfaces.IDbContextFactory, DbContextFactory>();
    builder.Services.AddSingleton<IConfigProvider, IConfigProviderImplementation>();
    builder.Services.AddSingleton<IAmbientDbContextLocator, AmbientDbContextLocator>();
    builder.Services.AddSingleton<DbContextScopeFactory>();
    builder.Services.AddSingleton<DbContextScopeFactoryDispatcher>();
    builder.Services.AddSingleton<IDbContextScopeFactory>(x => x.GetService<DbContextScopeFactoryDispatcher>()!);
    builder.Services.AddSingleton<IDbContextScopeContainer>(x => x.GetService<DbContextScopeFactoryDispatcher>()!);

    builder.Services.AddSignalR();

    builder.Services.AddScoped<ITicketService, TicketService>();
    builder.Services.AddScoped<ITShirtSizeService, TShirtSizeService>();
    builder.Services.AddScoped<ITicketEstimationService, TicketEstimationService>();
    builder.Services.AddScoped<ISessionCompletionService, SessionCompletionService>();

    // Learn more about configuring Swagger/OpenAPI at https://aka.ms/aspnetcore/swashbuckle
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen(options =>
    {
        options.AddEnumsWithValuesFixFilters();
        // Required so that nullable reference-type schemas (e.g. TeamRole?) emit
        // allOf + nullable:true instead of a bare $ref, which cannot carry sibling keywords.
        options.UseAllOfToExtendReferenceSchemas();
    });

    builder.Services.AddControllers();

    builder.Services.AddD9bolicCors(builder.Configuration);

    // --- OpenIddict Validation (token introspection against the Identity API) ---
    builder.Services.AddSingleton<IPlanningPokerValidationConfig, IPlanningPokerValidationConfigImplementation>();

    // Guard: dotnet swagger tofile sets EnvironmentName="Swagger" and cannot reach the
    // Identity server, so skip validation setup entirely in that build step.
    if (builder.Environment.EnvironmentName != "Swagger")
    {
        var validationConfig = new IPlanningPokerValidationConfigImplementation();

        builder.Services.AddOpenIddict()
            .AddValidation(options =>
            {
                options.SetIssuer(validationConfig.Authority);
                options.AddAudiences("planningpoker.api");
                options.UseIntrospection()
                    .SetClientId(validationConfig.ClientId)
                    .SetClientSecret(validationConfig.ClientSecret);
                // Identity runs with a self-signed cert; bypass validation on the
                // back-channel discovery + introspection HTTP calls.
                options.UseSystemNetHttp()
                    .ConfigureHttpClientHandler(h =>
                        h.ServerCertificateCustomValidationCallback =
                            HttpClientHandler.DangerousAcceptAnyServerCertificateValidator);
                options.UseAspNetCore();
            });

        builder.Services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = OpenIddict.Validation.AspNetCore.OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = OpenIddict.Validation.AspNetCore.OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
        });

        // Require authenticated users on all endpoints by default.
        // S2SOnly policy (EstimationCompletedHub): the planningpoker.api scope is not enough,
        // because user tokens issued to planningpoker.ui / scope.ui carry it too. The token's
        // client_id (from the introspection response) must be in PlanningPoker:S2S:AllowedClientIds.
        var allowedS2SClientIds = S2SClientPolicy.GetAllowedClientIds(builder.Configuration);
        builder.Services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();

            options.AddPolicy(S2SClientPolicy.PolicyName, policy =>
                policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(ctx => S2SClientPolicy.IsAllowedClient(ctx.User, allowedS2SClientIds)));
        });
    }

    var app = builder.Build();

    // Swagger is disabled on VM deployments (ASPNETCORE_ENVIRONMENT=Azure).
    if (!app.Environment.IsEnvironment("Azure"))
    {
        app.UseSwagger();
        app.UseSwaggerUI();
    }

    app.UseCors(D9bolic.Identity.Client.Extensions.CorsServiceCollectionExtensions.PolicyName);
    app.UseAuthentication();
    app.UseAuthorization();
    app.MapControllers();

    if (app.Environment.EnvironmentName != "Swagger")
    {
        // S2S-only push hub for Scope.API (and future subscribers) to receive
        // estimation-completed events without polling. See EstimationCompletedHub.
        app.MapHub<EstimationCompletedHub>("/hubs/estimation-completed");
    }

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
