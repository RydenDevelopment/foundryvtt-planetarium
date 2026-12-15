using Microsoft.EntityFrameworkCore;
using Planetarium.Core.Domain;

namespace Planetarium.Data;

/// <summary>
/// The model, shared by every provider. Table and column names are set explicitly
/// in snake_case so the hand-written SQL in Repositories/Sql/Queries matches the schema
/// and reads like plain SQL. The design and its reasons are in course-project/DATA-MODEL.md.
/// </summary>
public abstract class PlanetariumDbContext(DbContextOptions options) : DbContext(options)
{
    public DbSet<Instance> Instances => Set<Instance>();

    public DbSet<World> Worlds => Set<World>();

    public DbSet<Licence> Licences => Set<Licence>();

    public DbSet<Secret> Secrets => Set<Secret>();

    public DbSet<Setting> Settings => Set<Setting>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<Event> Events => Set<Event>();

    public DbSet<Backup> Backups => Set<Backup>();

    public DbSet<BackupCopy> BackupCopies => Set<BackupCopy>();

    public DbSet<BackupDestination> BackupDestinations => Set<BackupDestination>();

    public DbSet<BackupSchedule> BackupSchedules => Set<BackupSchedule>();

    public DbSet<BackupScheduleDestination> BackupScheduleDestinations => Set<BackupScheduleDestination>();

    public DbSet<NotificationTarget> NotificationTargets => Set<NotificationTarget>();

    public DbSet<EventDelivery> EventDeliveries => Set<EventDelivery>();

    /// <summary>The <c>v_backup_overview</c> view (read-only; created by the BackupOverviewView migration).</summary>
    public DbSet<BackupOverview> BackupOverviews => Set<BackupOverview>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Secret>(e =>
        {
            e.ToTable("secrets");
            e.HasKey(s => s.Name);
            e.Property(s => s.Name).HasColumnName("name").HasMaxLength(100);
            e.Property(s => s.ValueEncrypted).HasColumnName("value_encrypted").HasColumnType("text").IsRequired();
            e.Property(s => s.UpdatedUtc).HasColumnName("updated_utc");
        });

        modelBuilder.Entity<Setting>(e =>
        {
            e.ToTable("settings");
            e.HasKey(s => s.Name);
            e.Property(s => s.Name).HasColumnName("name").HasMaxLength(100);
            e.Property(s => s.Value).HasColumnName("value").HasMaxLength(2000).IsRequired();
            e.Property(s => s.UpdatedUtc).HasColumnName("updated_utc");
        });

        modelBuilder.Entity<Licence>(e =>
        {
            e.ToTable("licences");
            e.HasKey(l => l.Id);
            e.Property(l => l.Id).HasColumnName("id");
            e.Property(l => l.Label).HasColumnName("label").HasMaxLength(100).IsRequired();
            e.Property(l => l.KeySecret).HasColumnName("key_secret").HasMaxLength(100).IsRequired();
            e.Property(l => l.CreatedUtc).HasColumnName("created_utc");
            e.HasIndex(l => l.Label).IsUnique().HasDatabaseName("ux_licences_label");
            e.HasIndex(l => l.KeySecret).IsUnique().HasDatabaseName("ux_licences_key_secret");
            e.HasOne<Secret>().WithMany().HasForeignKey(l => l.KeySecret)
                .HasConstraintName("fk_licences_secrets").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Instance>(e =>
        {
            e.ToTable("instances", t => t.HasCheckConstraint("ck_instances_mode", In<InstanceMode>("mode")));
            e.HasKey(i => i.Id);
            // Id is also part of the launch-world foreign key, which turns off value generation by
            // convention; switch it back on. The DataModelV1 migrations are hand-edited so the column
            // keeps its auto-increment (see the comment there).
            e.Property(i => i.Id).HasColumnName("id").ValueGeneratedOnAdd();
            e.Property(i => i.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(i => i.ServiceName).HasColumnName("service_name").HasMaxLength(63).IsRequired();
            e.Property(i => i.Hostname).HasColumnName("hostname").HasMaxLength(253);
            e.Property(i => i.FoundryVersion).HasColumnName("foundry_version").HasMaxLength(20).IsRequired();
            e.Property(i => i.Mode).HasColumnName("mode").HasConversion<string>().HasMaxLength(20).IsRequired();
            e.Property(i => i.LicenceId).HasColumnName("licence_id");
            e.Property(i => i.AdminKeySecret).HasColumnName("admin_key_secret").HasMaxLength(100);
            e.Property(i => i.LaunchWorldId).HasColumnName("launch_world_id");
            e.Property(i => i.CreatedUtc).HasColumnName("created_utc");
            e.Property(i => i.ArchivedUtc).HasColumnName("archived_utc");
            e.HasIndex(i => i.ServiceName).IsUnique().HasDatabaseName("ux_instances_service_name");
            e.HasIndex(i => i.AdminKeySecret).IsUnique().HasDatabaseName("ux_instances_admin_key_secret");

            e.HasOne(i => i.Licence).WithMany().HasForeignKey(i => i.LicenceId)
                .HasConstraintName("fk_instances_licences").OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Secret>().WithMany().HasForeignKey(i => i.AdminKeySecret)
                .HasConstraintName("fk_instances_secrets").OnDelete(DeleteBehavior.Restrict);

            // Composite: (id, launch_world_id) -> worlds (instance_id, id), so an instance can only
            // launch one of its own worlds. RESTRICT: the app clears it before deleting that world
            // or the instance (SET NULL is impossible: it would also clear id).
            e.HasOne(i => i.LaunchWorld).WithMany()
                .HasForeignKey(i => new { i.Id, i.LaunchWorldId })
                .HasPrincipalKey(w => new { w.InstanceId, w.Id })
                .HasConstraintName("fk_instances_launch_world").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<World>(e =>
        {
            e.ToTable("worlds");
            e.HasKey(w => w.Id);
            e.Property(w => w.Id).HasColumnName("id");
            e.Property(w => w.InstanceId).HasColumnName("instance_id");
            e.Property(w => w.FoundryId).HasColumnName("foundry_id").HasMaxLength(100).IsRequired();
            e.Property(w => w.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            e.Property(w => w.ArchivedUtc).HasColumnName("archived_utc");
            e.HasIndex(w => new { w.InstanceId, w.FoundryId }).IsUnique().HasDatabaseName("ux_worlds_instance_foundry_id");
            // Target of the composite foreign keys from instances and backup_schedules.
            e.HasAlternateKey(w => new { w.InstanceId, w.Id }).HasName("ux_worlds_instance_id");
            e.HasOne(w => w.Instance).WithMany(i => i.Worlds).HasForeignKey(w => w.InstanceId)
                .HasConstraintName("fk_worlds_instances").OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Job>(e =>
        {
            e.ToTable("jobs", t =>
            {
                t.HasCheckConstraint("ck_jobs_type", In<JobType>("type"));
                t.HasCheckConstraint("ck_jobs_triggered_by", In<JobTrigger>("triggered_by"));
                t.HasCheckConstraint("ck_jobs_status", In<JobStatus>("status"));
                t.HasCheckConstraint("ck_jobs_finished_after_started",
                    "finished_utc IS NULL OR (started_utc IS NOT NULL AND finished_utc >= started_utc)");
            });
            e.HasKey(j => j.Id);
            e.Property(j => j.Id).HasColumnName("id");
            e.Property(j => j.InstanceId).HasColumnName("instance_id");
            e.Property(j => j.Type).HasColumnName("type").HasConversion<string>().HasMaxLength(20);
            e.Property(j => j.TriggeredBy).HasColumnName("triggered_by").HasConversion<string>().HasMaxLength(20);
            e.Property(j => j.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(j => j.QueuedUtc).HasColumnName("queued_utc");
            e.Property(j => j.StartedUtc).HasColumnName("started_utc");
            e.Property(j => j.FinishedUtc).HasColumnName("finished_utc");
            e.Property(j => j.ErrorMessage).HasColumnName("error_message").HasMaxLength(2000);
            e.HasOne<Instance>().WithMany().HasForeignKey(j => j.InstanceId)
                .HasConstraintName("fk_jobs_instances").OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Event>(e =>
        {
            e.ToTable("events", t => t.HasCheckConstraint("ck_events_severity", In<EventSeverity>("severity")));
            e.HasKey(v => v.Id);
            e.Property(v => v.Id).HasColumnName("id");
            e.Property(v => v.OccurredUtc).HasColumnName("occurred_utc");
            e.Property(v => v.Severity).HasColumnName("severity").HasConversion<string>().HasMaxLength(20);
            e.Property(v => v.Type).HasColumnName("type").HasMaxLength(50).IsRequired();
            e.Property(v => v.Message).HasColumnName("message").HasMaxLength(1000).IsRequired();
            e.Property(v => v.InstanceId).HasColumnName("instance_id");
            e.Property(v => v.InstanceName).HasColumnName("instance_name").HasMaxLength(200);
            e.Property(v => v.JobId).HasColumnName("job_id");
            e.HasIndex(v => v.OccurredUtc).HasDatabaseName("ix_events_occurred_utc");
            e.HasOne<Instance>().WithMany().HasForeignKey(v => v.InstanceId)
                .HasConstraintName("fk_events_instances").OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Job>().WithMany().HasForeignKey(v => v.JobId)
                .HasConstraintName("fk_events_jobs").OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<BackupDestination>(e =>
        {
            e.ToTable("backup_destinations", t => t.HasCheckConstraint("ck_backup_destinations_kind", In<DestinationKind>("kind")));
            e.HasKey(d => d.Id);
            e.Property(d => d.Id).HasColumnName("id");
            e.Property(d => d.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            e.Property(d => d.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
            e.Property(d => d.Location).HasColumnName("location").HasMaxLength(500).IsRequired();
            e.Property(d => d.CredentialsSecret).HasColumnName("credentials_secret").HasMaxLength(100);
            e.Property(d => d.IsEnabled).HasColumnName("is_enabled");
            e.HasIndex(d => d.Name).IsUnique().HasDatabaseName("ux_backup_destinations_name");
            e.HasIndex(d => d.CredentialsSecret).IsUnique().HasDatabaseName("ux_backup_destinations_credentials_secret");
            e.HasOne<Secret>().WithMany().HasForeignKey(d => d.CredentialsSecret)
                .HasConstraintName("fk_backup_destinations_secrets").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Backup>(e =>
        {
            e.ToTable("backups", t => t.HasCheckConstraint("ck_backups_size", "size_bytes >= 0"));
            e.HasKey(b => b.Id);
            e.Property(b => b.Id).HasColumnName("id");
            e.Property(b => b.InstanceId).HasColumnName("instance_id");
            e.Property(b => b.WorldId).HasColumnName("world_id");
            e.Property(b => b.JobId).HasColumnName("job_id");
            e.Property(b => b.InstanceName).HasColumnName("instance_name").HasMaxLength(200).IsRequired();
            e.Property(b => b.WorldTitle).HasColumnName("world_title").HasMaxLength(200);
            e.Property(b => b.FoundryVersion).HasColumnName("foundry_version").HasMaxLength(20).IsRequired();
            e.Property(b => b.Notes).HasColumnName("notes").HasMaxLength(500);
            e.Property(b => b.FileName).HasColumnName("file_name").HasMaxLength(255).IsRequired();
            e.Property(b => b.SizeBytes).HasColumnName("size_bytes");
            e.Property(b => b.Sha256).HasColumnName("sha256").HasMaxLength(64).IsFixedLength().IsRequired();
            e.Property(b => b.CreatedUtc).HasColumnName("created_utc");
            e.HasIndex(b => b.FileName).IsUnique().HasDatabaseName("ux_backups_file_name");
            e.HasIndex(b => b.CreatedUtc).HasDatabaseName("ix_backups_created_utc");
            // Plain foreign keys (not composite): deleting the world must not clear instance_id too.
            e.HasOne<Instance>().WithMany().HasForeignKey(b => b.InstanceId)
                .HasConstraintName("fk_backups_instances").OnDelete(DeleteBehavior.SetNull);
            e.HasOne<World>().WithMany().HasForeignKey(b => b.WorldId)
                .HasConstraintName("fk_backups_worlds").OnDelete(DeleteBehavior.SetNull);
            e.HasOne<Job>().WithMany().HasForeignKey(b => b.JobId)
                .HasConstraintName("fk_backups_jobs").OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<BackupCopy>(e =>
        {
            e.ToTable("backup_copies", t =>
            {
                t.HasCheckConstraint("ck_backup_copies_status", In<CopyStatus>("status"));
                t.HasCheckConstraint("ck_backup_copies_copied",
                    "status NOT IN ('Copied', 'Verified') OR copied_utc IS NOT NULL");
                t.HasCheckConstraint("ck_backup_copies_verified",
                    "status <> 'Verified' OR verified_utc IS NOT NULL");
            });
            e.HasKey(c => new { c.BackupId, c.DestinationId });
            e.Property(c => c.BackupId).HasColumnName("backup_id");
            e.Property(c => c.DestinationId).HasColumnName("destination_id");
            e.Property(c => c.Path).HasColumnName("path").HasMaxLength(1000).IsRequired();
            e.Property(c => c.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(c => c.CopiedUtc).HasColumnName("copied_utc");
            e.Property(c => c.VerifiedUtc).HasColumnName("verified_utc");
            e.HasOne<Backup>().WithMany(b => b.Copies).HasForeignKey(c => c.BackupId)
                .HasConstraintName("fk_backup_copies_backups").OnDelete(DeleteBehavior.Cascade);
            e.HasOne<BackupDestination>().WithMany().HasForeignKey(c => c.DestinationId)
                .HasConstraintName("fk_backup_copies_destinations").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BackupSchedule>(e =>
        {
            e.ToTable("backup_schedules", t => t.HasCheckConstraint("ck_backup_schedules_keep",
                "keep_daily >= 0 AND keep_weekly >= 0 AND keep_monthly >= 0"));
            e.HasKey(s => s.Id);
            e.Property(s => s.Id).HasColumnName("id");
            e.Property(s => s.InstanceId).HasColumnName("instance_id");
            e.Property(s => s.WorldId).HasColumnName("world_id");
            e.Property(s => s.Cron).HasColumnName("cron").HasMaxLength(100).IsRequired();
            e.Property(s => s.KeepDaily).HasColumnName("keep_daily");
            e.Property(s => s.KeepWeekly).HasColumnName("keep_weekly");
            e.Property(s => s.KeepMonthly).HasColumnName("keep_monthly");
            e.Property(s => s.IsEnabled).HasColumnName("is_enabled");
            e.Property(s => s.LastRunUtc).HasColumnName("last_run_utc");
            e.HasOne<Instance>().WithMany().HasForeignKey(s => s.InstanceId)
                .HasConstraintName("fk_backup_schedules_instances").OnDelete(DeleteBehavior.Cascade);
            // Composite: a per-world schedule's world always belongs to the schedule's instance.
            // A NULL world_id (whole-instance schedule) skips the check.
            e.HasOne<World>().WithMany()
                .HasForeignKey(s => new { s.InstanceId, s.WorldId })
                .HasPrincipalKey(w => new { w.InstanceId, w.Id })
                .HasConstraintName("fk_backup_schedules_worlds").OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<BackupScheduleDestination>(e =>
        {
            e.ToTable("backup_schedule_destinations");
            e.HasKey(sd => new { sd.ScheduleId, sd.DestinationId });
            e.Property(sd => sd.ScheduleId).HasColumnName("schedule_id");
            e.Property(sd => sd.DestinationId).HasColumnName("destination_id");
            e.HasOne<BackupSchedule>().WithMany(s => s.Destinations).HasForeignKey(sd => sd.ScheduleId)
                .HasConstraintName("fk_backup_schedule_destinations_schedules").OnDelete(DeleteBehavior.Cascade);
            e.HasOne<BackupDestination>().WithMany().HasForeignKey(sd => sd.DestinationId)
                .HasConstraintName("fk_backup_schedule_destinations_destinations").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<NotificationTarget>(e =>
        {
            e.ToTable("notification_targets", t =>
            {
                t.HasCheckConstraint("ck_notification_targets_kind", In<NotificationKind>("kind"));
                t.HasCheckConstraint("ck_notification_targets_min_severity", In<EventSeverity>("min_severity"));
            });
            e.HasKey(n => n.Id);
            e.Property(n => n.Id).HasColumnName("id");
            e.Property(n => n.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            e.Property(n => n.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
            e.Property(n => n.TargetSecret).HasColumnName("target_secret").HasMaxLength(100).IsRequired();
            e.Property(n => n.MinSeverity).HasColumnName("min_severity").HasConversion<string>().HasMaxLength(20);
            e.Property(n => n.IsEnabled).HasColumnName("is_enabled");
            e.HasIndex(n => n.Name).IsUnique().HasDatabaseName("ux_notification_targets_name");
            e.HasIndex(n => n.TargetSecret).IsUnique().HasDatabaseName("ux_notification_targets_target_secret");
            e.HasOne<Secret>().WithMany().HasForeignKey(n => n.TargetSecret)
                .HasConstraintName("fk_notification_targets_secrets").OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EventDelivery>(e =>
        {
            e.ToTable("event_deliveries", t =>
            {
                t.HasCheckConstraint("ck_event_deliveries_status", In<DeliveryStatus>("status"));
                t.HasCheckConstraint("ck_event_deliveries_attempts", "attempts >= 0");
            });
            e.HasKey(d => new { d.EventId, d.TargetId });
            e.Property(d => d.EventId).HasColumnName("event_id");
            e.Property(d => d.TargetId).HasColumnName("target_id");
            e.Property(d => d.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            e.Property(d => d.Attempts).HasColumnName("attempts");
            e.Property(d => d.SentUtc).HasColumnName("sent_utc");
            e.Property(d => d.ErrorMessage).HasColumnName("error_message").HasMaxLength(1000);
            e.HasOne<Event>().WithMany().HasForeignKey(d => d.EventId)
                .HasConstraintName("fk_event_deliveries_events").OnDelete(DeleteBehavior.Cascade);
            e.HasOne<NotificationTarget>().WithMany().HasForeignKey(d => d.TargetId)
                .HasConstraintName("fk_event_deliveries_targets").OnDelete(DeleteBehavior.Cascade);
        });

        // A view, not a table: EF reads it but never creates or changes it. The CREATE VIEW is
        // hand-written in the BackupOverviewView migrations.
        modelBuilder.Entity<BackupOverview>(e =>
        {
            e.ToView("v_backup_overview");
            e.HasNoKey();
            e.Property(v => v.BackupId).HasColumnName("backup_id");
            e.Property(v => v.CreatedUtc).HasColumnName("created_utc");
            e.Property(v => v.InstanceId).HasColumnName("instance_id");
            e.Property(v => v.InstanceName).HasColumnName("instance_name");
            e.Property(v => v.WorldId).HasColumnName("world_id");
            e.Property(v => v.WorldTitle).HasColumnName("world_title");
            e.Property(v => v.FoundryVersion).HasColumnName("foundry_version");
            e.Property(v => v.Notes).HasColumnName("notes");
            e.Property(v => v.FileName).HasColumnName("file_name");
            e.Property(v => v.SizeBytes).HasColumnName("size_bytes");
            e.Property(v => v.JobStatus).HasColumnName("job_status").HasConversion<string>();
            e.Property(v => v.TriggeredBy).HasColumnName("triggered_by").HasConversion<string>();
            e.Property(v => v.Copies).HasColumnName("copies");
            e.Property(v => v.VerifiedCopies).HasColumnName("verified_copies");
            e.Property(v => v.CopiedCopies).HasColumnName("copied_copies");
            e.Property(v => v.PendingCopies).HasColumnName("pending_copies");
            e.Property(v => v.FailedCopies).HasColumnName("failed_copies");
        });

        NameForeignKeyIndexes(modelBuilder);
    }

    /// <summary>A CHECK that limits a text column to the names of an enum, e.g. "mode IN ('Dedicated', 'Rotating')".</summary>
    private static string In<TEnum>(string column) where TEnum : struct, Enum =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<TEnum>().Select(n => $"'{n}'"))})";

    /// <summary>Gives the indexes EF adds for foreign keys snake_case names (ix_table_column).</summary>
    private static void NameForeignKeyIndexes(ModelBuilder modelBuilder)
    {
        foreach (var entity in modelBuilder.Model.GetEntityTypes())
        {
            var table = entity.GetTableName();
            foreach (var index in entity.GetIndexes().Where(i => i.GetDatabaseName()?.StartsWith("IX_") == true))
            {
                var columns = index.Properties.Select(p => p.GetColumnName());
                index.SetDatabaseName($"ix_{table}_{string.Join("_", columns)}");
            }
        }
    }
}

/// <summary>MySQL context. Owns the migrations in Migrations/MySql.</summary>
public class MySqlPlanetariumDbContext(DbContextOptions<MySqlPlanetariumDbContext> options)
    : PlanetariumDbContext(options);

/// <summary>SQLite context. Owns the migrations in Migrations/Sqlite.</summary>
public class SqlitePlanetariumDbContext(DbContextOptions<SqlitePlanetariumDbContext> options)
    : PlanetariumDbContext(options);
