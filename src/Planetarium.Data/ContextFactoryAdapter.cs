using Microsoft.EntityFrameworkCore;

namespace Planetarium.Data;

/// <summary>Exposes a provider-specific context factory as a factory for the shared base context.</summary>
internal sealed class ContextFactoryAdapter<TContext>(IDbContextFactory<TContext> inner)
    : IDbContextFactory<PlanetariumDbContext>
    where TContext : PlanetariumDbContext
{
    public PlanetariumDbContext CreateDbContext() => inner.CreateDbContext();
}
