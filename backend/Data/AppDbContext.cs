
using Microsoft.EntityFrameworkCore;
using backend.Models;

namespace backend.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public DbSet<Event> Events => Set<Event>();

    public DbSet<Alert> Alerts => Set<Alert>();

    public DbSet<EarlyWarningEpisode> EarlyWarningEpisodes => Set<EarlyWarningEpisode>();

    public DbSet<EarlyWarningReport> EarlyWarningReports => Set<EarlyWarningReport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Event>(entity =>
        {
            entity.ToTable("events");

            entity.HasKey(e => e.EventId);

            entity.Property(e => e.EventId)
                .HasColumnName("event_id")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.MachineId)
                .HasColumnName("machine_id")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Timestamp)
                .HasColumnName("timestamp")
                .HasColumnType("timestamp with time zone")
                .IsRequired();

            entity.Property(e => e.Severity)
                .HasColumnName("severity")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Code)
                .HasColumnName("code")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Message)
                .HasColumnName("message")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Status)
                .HasColumnName("status")
                .HasColumnType("text")
                .HasDefaultValue("NEW")
                .IsRequired();
        });

        modelBuilder.Entity<Alert>(entity =>
        {
            entity.ToTable("alerts");

            entity.HasKey(a => a.AlertId);

            entity.Property(a => a.AlertId)
                .HasColumnName("alert_id")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(a => a.EventId)
                .HasColumnName("event_id")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(a => a.MachineId)
                .HasColumnName("machine_id")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(a => a.RuleName)
                .HasColumnName("rule_name")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(a => a.Severity)
                .HasColumnName("severity")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(a => a.TriggeredAt)
                .HasColumnName("triggered_at")
                .HasColumnType("timestamp with time zone")
                .IsRequired();

            entity.Property(a => a.DeliveryStatus)
                .HasColumnName("delivery_status")
                .HasColumnType("text")
                .HasDefaultValue("PENDING")
                .IsRequired();
            
            entity.Property(a => a.Attempts)
                .HasColumnName("attempts")
                .HasColumnType("integer")
                .HasDefaultValue(0)
                .IsRequired();
                
            entity.Property(a => a.LastHttpStatus)
                .HasColumnName("last_http_status");

            entity.HasIndex(a => new { a.EventId, a.RuleName })
                .IsUnique()
                .HasDatabaseName("ix_alerts_event_id_rule_name");

        });

        modelBuilder.Entity<EarlyWarningEpisode>(entity =>
        {
            entity.ToTable("early_warning_episodes");
            entity.HasKey(e => e.EpisodeId);
            entity.Property(e => e.EpisodeId).HasColumnName("episode_id").HasColumnType("text");
            entity.Property(e => e.MachineId).HasColumnName("machine_id").HasColumnType("text").IsRequired();
            entity.Property(e => e.Status).HasColumnName("status").HasColumnType("text").IsRequired();
            entity.Property(e => e.StartedAt).HasColumnName("started_at").HasColumnType("timestamp with time zone");
            entity.Property(e => e.DetectedAt).HasColumnName("detected_at").HasColumnType("timestamp with time zone");
            entity.Property(e => e.LastUpdatedAt).HasColumnName("last_updated_at").HasColumnType("timestamp with time zone");
            entity.Property(e => e.EndedAt).HasColumnName("ended_at").HasColumnType("timestamp with time zone");
            entity.Property(e => e.BaselineWarnAverage).HasColumnName("baseline_warn_average").HasPrecision(12, 3);
            entity.Property(e => e.Threshold).HasColumnName("threshold").HasPrecision(12, 3);
            entity.Property(e => e.CurrentWarnCount).HasColumnName("current_warn_count");
            entity.Property(e => e.WindowSeconds).HasColumnName("window_seconds");
            entity.Property(e => e.BaselineWindowCount).HasColumnName("baseline_window_count");
            entity.Property(e => e.RequiredConsecutiveWindows).HasColumnName("required_consecutive_windows");
            entity.Property(e => e.RuleVersion).HasColumnName("rule_version").HasColumnType("text");
            entity.Property(e => e.WarningReason).HasColumnName("warning_reason").HasColumnType("text");
            entity.Property(e => e.SourceEventIds).HasColumnName("source_event_ids").HasColumnType("jsonb");
            entity.Property(e => e.WindowMetricsJson).HasColumnName("window_metrics").HasColumnType("jsonb").IsRequired();
            entity.HasIndex(e => new { e.MachineId, e.Status }).HasDatabaseName("ix_early_warning_episodes_machine_status");
        });

        modelBuilder.Entity<EarlyWarningReport>(entity =>
        {
            entity.ToTable("early_warning_reports");
            entity.HasKey(r => r.ReportId);
            entity.Property(r => r.ReportId).HasColumnName("report_id").HasColumnType("text");
            entity.Property(r => r.EpisodeId).HasColumnName("episode_id").HasColumnType("text").IsRequired();
            entity.Property(r => r.Version).HasColumnName("version");
            entity.Property(r => r.Status).HasColumnName("status").HasColumnType("text").IsRequired();
            entity.Property(r => r.EvidenceJson).HasColumnName("evidence_json").HasColumnType("jsonb").IsRequired();
            entity.Property(r => r.Summary).HasColumnName("summary").HasColumnType("text");
            entity.Property(r => r.Hypotheses).HasColumnName("hypotheses").HasColumnType("jsonb");
            entity.Property(r => r.RecommendedChecks).HasColumnName("recommended_checks").HasColumnType("jsonb");
            entity.Property(r => r.DataLimitations).HasColumnName("data_limitations").HasColumnType("jsonb");
            entity.Property(r => r.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
            entity.Property(r => r.ErrorMessage).HasColumnName("error_message").HasColumnType("text");
            entity.HasOne<EarlyWarningEpisode>().WithMany().HasForeignKey(r => r.EpisodeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(r => new { r.EpisodeId, r.Version }).IsUnique().HasDatabaseName("ix_early_warning_reports_episode_version");
        });
    }
}
