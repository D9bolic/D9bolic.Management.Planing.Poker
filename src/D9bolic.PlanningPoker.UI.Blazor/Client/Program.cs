using D9bolic.Identity.Client.Extensions;
using D9bolic.PlanningPoker.UI.Blazor.Client.Utils;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthenticationStateDeserialization();
builder.Services.AddScoped(sp => new HttpClient
{
    BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
});

builder.Services.AddD9bolicBrowserTokenAuth();
builder.Services.AddPlanningPokerUiComponents();

var host = builder.Build();
await host.RunAsync();
