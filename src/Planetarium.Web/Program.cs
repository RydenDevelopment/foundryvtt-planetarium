using Microsoft.AspNetCore.DataProtection;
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
// Data Protection's key ring encrypts the secrets in the database (and antiforgery tokens). It lives in
// the data volume, so it survives a new container; without it, stored secrets can't be read.
builder.Services.AddDataProtection()
    .SetApplicationName("Planetarium")
    .PersistKeysToFileSystem(new DirectoryInfo(builder.Configuration["DataProtection:KeysPath"] ?? "data/keys"));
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
