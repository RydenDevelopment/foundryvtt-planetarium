using Planetarium.Data;
using Planetarium.Docker;
using Planetarium.Web.Components;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

// Storage:Provider (MySql | Sqlite) and Storage:QueryMode (Sql | Linq) pick the implementation.
builder.Services.AddPlanetariumData(builder.Configuration);
// Docker:Host (or DOCKER_HOST) points at the Docker API; Foundry containers are found through it.
builder.Services.AddPlanetariumDocker(builder.Configuration);
builder.Services.AddScoped<Planetarium.Web.Services.ThemeService>();
builder.Services.AddScoped<Planetarium.Web.Services.FoundryOverview>();
builder.Services.AddScoped<Planetarium.Web.Services.WorldScanner>();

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
