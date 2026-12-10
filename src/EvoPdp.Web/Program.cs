using EvoPdp.Web;
using EvoPdp.Web.Services;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddTransient<ClientHeaderHandler>();
builder.Services.AddHttpClient<ApiClient>(c => c.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress))
    .AddHttpMessageHandler<ClientHeaderHandler>();
builder.Services.AddScoped<SessionState>();
builder.Services.AddMudServices();

await builder.Build().RunAsync();
