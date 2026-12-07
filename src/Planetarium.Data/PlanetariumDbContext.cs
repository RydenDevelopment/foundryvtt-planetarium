using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;

namespace Planetarium.Data;

/// <summary>
/// The model, shared by every provider. Table and column names are set explicitly
/// in snake_case so the hand-written SQL in Repositories/RawSql matches the schema
/// and reads like plain SQL.
/// </summary>
public abstract class PlanetariumDbContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<Instance> Instances => Set<Instance>();

    public DbSet<World> Worlds => Set<World>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Instance>(e =>
        {
            e.ToTable("instances");
            e.HasKey(i => i.Id);
            e.Property(i => i.Id).HasColumnName("id");
            e.Property(i => i.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(i => i.ServiceName).HasColumnName("service_name").HasMaxLength(63).IsRequired();
            e.Property(i => i.Hostname).HasColumnName("hostname").HasMaxLength(253);
            e.Property(i => i.FoundryVersion).HasColumnName("foundry_version").HasMaxLength(20);
            e.Property(i => i.Mode).HasColumnName("mode").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(i => i.CreatedUtc).HasColumnName("created_utc");
            e.HasIndex(i => i.ServiceName).IsUnique().HasDatabaseName("ux_instances_service_name");
        });

        modelBuilder.Entity<World>(e =>
        {
            e.ToTable("worlds");
            e.HasKey(w => w.Id);
            e.Property(w => w.Id).HasColumnName("id");
            e.Property(w => w.InstanceId).HasColumnName("instance_id");
            e.Property(w => w.FoundryId).HasColumnName("foundry_id").HasMaxLength(100).IsRequired();
            e.Property(w => w.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            e.Property(w => w.GameSystem).HasColumnName("game_system").HasMaxLength(100);
            e.Property(w => w.IsActive).HasColumnName("is_active");
            e.Property(w => w.LastPlayedUtc).HasColumnName("last_played_utc");
            e.HasIndex(w => new { w.InstanceId, w.FoundryId }).IsUnique().HasDatabaseName("ux_worlds_instance_foundry_id");
            e.HasOne(w => w.Instance)
                .WithMany(i => i.Worlds)
                .HasForeignKey(w => w.InstanceId)
                .HasConstraintName("fk_worlds_instances")
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}

/// <summary>MySQL context. Owns the migrations in Migrations/MySql.</summary>
public class MySqlPlanetariumDbContext(DbContextOptions<MySqlPlanetariumDbContext> options)
    : PlanetariumDbContext(options);

/// <summary>SQLite context. Owns the migrations in Migrations/Sqlite.</summary>
public class SqlitePlanetariumDbContext(DbContextOptions<SqlitePlanetariumDbContext> options)
    : PlanetariumDbContext(options);
