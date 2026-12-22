using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using FourLine.UI.Servicios;
using FourLine.Web;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddScoped(sp => new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });

// Direccion de FourLine.Api (wwwroot/appsettings.json).
builder.Services.AddFourLineCliente(
    builder.Configuration["ApiBaseUrl"] ?? "https://localhost:7052/");

await builder.Build().RunAsync();
