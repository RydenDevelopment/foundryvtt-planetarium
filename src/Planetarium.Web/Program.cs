using Planetarium.Data;
using Planetarium.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Storage:Provider (MySql | Sqlite) and Storage:QueryMode (Sql | Linq) pick the implementation.
builder.Services.AddPlanetariumData(builder.Configuration);
builder.Services.AddScoped<Planetarium.Web.Services.ThemeService>();

var app = builder.Build();

await app.Services.MigratePlanetariumDatabaseAsync();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

// No HTTPS redirection: in production TLS ends at the Cloudflare Tunnel and the
// container serves plain HTTP on the internal Docker network.
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
