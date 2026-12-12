using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wayd.AppIntegration.Domain.Models.AzureOpenAI;
using Wayd.AppIntegration.Domain.Models.Entra;
using Wayd.AppIntegration.Domain.Models.Workday;
using Wayd.AppIntegration.Domain.Models.Teams;
using Wayd.Common.Domain.AppIntegrations;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Enums.AppIntegrations;
using Wayd.Common.Domain.Models;
using Wayd.Infrastructure.Persistence.Converters;
using Wayd.Infrastructure.Persistence.Extensions;

namespace Wayd.Infrastructure.Persistence.Configuration;

public class ConnectionConfig : IEntityTypeConfiguration<Connection>
{
    public void Configure(EntityTypeBuilder<Connection> builder)
    {
        builder.ToTable("Connections", SchemaNames.AppIntegration);

        builder.HasKey(c => c.Id);
        builder.HasDiscriminator(c => c.Connector)
            .HasValue<AzureDevOpsBoardsConnection>(Connector.AzureDevOps)
            .HasValue<AzureOpenAIConnection>(Connector.AzureOpenAI)
            .HasValue<EntraConnection>(Connector.Entra)
            .HasValue<WorkdayConnection>(Connector.Workday)
            .HasValue<TeamsConnection>(Connector.Teams);

        builder.HasIndex(c => new { c.Id, c.IsDeleted })
            .WhereNotDeleted();
        builder.HasIndex(c => new { c.Connector, c.IsActive, c.IsDeleted })
            .IncludeProperties(c => new { c.Id, c.Name })
            .WhereNotDeleted();
        builder.HasIndex(c => new { c.IsActive, c.IsDeleted })
            .WhereNotDeleted();

        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(128);
        builder.Property(c => c.Description).HasMaxLength(1024);
        builder.Property(w => w.Connector).IsRequired()
            .HasConversion<EnumConverter<Connector>>()
            .HasColumnType("varchar")
            .HasMaxLength(32);
        builder.Property(c => c.IsActive);
        builder.Property(c => c.IsValidConfiguration);

        // A connection's configuration is one column written whole, so of two writes racing on one connection (a
        // workspace take over and a sync refreshing the holder's projects) the later would silently undo the earlier.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        // Soft Delete
        builder.Property(c => c.Deleted);
        builder.Property(c => c.DeletedBy);
        builder.Property(c => c.IsDeleted);

        // Relationships
        builder.HasOne<ExternalSystem>()
            .WithMany()
            .HasForeignKey(c => c.ExternalSystemId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class ExternalSystemConfig : IEntityTypeConfiguration<ExternalSystem>
{
    public void Configure(EntityTypeBuilder<ExternalSystem> builder)
    {
        builder.ToTable("ExternalSystems", SchemaNames.AppIntegration);

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.HasIndex(s => new { s.Connector, s.SystemId })
            .IsUnique();

        builder.Property(s => s.Connector).IsRequired()
            .HasConversion<EnumConverter<Connector>>()
            .HasColumnType("varchar")
            .HasMaxLength(32);
        builder.Property(s => s.SystemId).IsRequired()
            .HasColumnType("varchar")
            .HasMaxLength(ExternalSystem.SystemIdMaxLength);
        builder.Property(s => s.Name).IsRequired().HasMaxLength(ExternalSystem.NameMaxLength);
        builder.Property(s => s.BaseUrl).HasMaxLength(ExternalSystem.BaseUrlMaxLength);

        builder.ComplexProperty(s => s.LinkTemplates, options =>
        {
            options.Property(t => t.WorkItem).HasColumnName("WorkItemUrlTemplate").HasMaxLength(ExternalLinkTemplates.TemplateMaxLength);
            options.Property(t => t.Workspace).HasColumnName("WorkspaceUrlTemplate").HasMaxLength(ExternalLinkTemplates.TemplateMaxLength);
            options.Property(t => t.Sprint).HasColumnName("SprintUrlTemplate").HasMaxLength(ExternalLinkTemplates.TemplateMaxLength);
        });
    }
}

public class AzureDevOpsBoardsConnectionConfig : IEntityTypeConfiguration<AzureDevOpsBoardsConnection>
{
    public void Configure(EntityTypeBuilder<AzureDevOpsBoardsConnection> builder)
    {
        builder.Property(c => c.Configuration)
            .HasEncryptedJsonConversion()
            .HasColumnName("Configuration");

        builder.OwnsOne(c => c.TeamConfiguration, ownedBuilder =>
        {
            ownedBuilder.ToJson();
            ownedBuilder.OwnsMany(conf => conf.WorkspaceTeams);
        });

        // ISyncableConnection properties
        builder.Property(c => c.SystemId)
            .HasColumnType("varchar")
            .HasMaxLength(64)
            .IsRequired(false);
    }
}

public class AzureOpenAIConnectionConfig : IEntityTypeConfiguration<AzureOpenAIConnection>
{
    public void Configure(EntityTypeBuilder<AzureOpenAIConnection> builder)
    {
        builder.Property(c => c.Configuration)
            .HasEncryptedJsonConversion()
            .HasColumnName("Configuration");
    }
}

public class EntraConnectionConfig : IEntityTypeConfiguration<EntraConnection>
{
    public void Configure(EntityTypeBuilder<EntraConnection> builder)
    {
        builder.Property(c => c.Configuration)
            .HasEncryptedJsonConversion()
            .HasColumnName("Configuration");
    }
}

public class WorkdayConnectionConfig : IEntityTypeConfiguration<WorkdayConnection>
{
    public void Configure(EntityTypeBuilder<WorkdayConnection> builder)
    {
        builder.Property(c => c.Configuration)
            .HasEncryptedJsonConversion()
            .HasColumnName("Configuration");
    }
}

public class TeamsConnectionConfig : IEntityTypeConfiguration<TeamsConnection>
{
    public void Configure(EntityTypeBuilder<TeamsConnection> builder)
    {
        builder.Property(c => c.Configuration)
            .HasEncryptedJsonConversion()
            .HasColumnName("Configuration");
    }
}

/// <summary>Maps a connection's work item history cursor: one row per connection, keyed by it.</summary>
public class ConnectionHistoryCursorConfig : IEntityTypeConfiguration<ConnectionHistoryCursor>
{
    /// <summary>Maps the table, its key, the watermark's length, and the covered workspaces as a JSON array.</summary>
    public void Configure(EntityTypeBuilder<ConnectionHistoryCursor> builder)
    {
        builder.ToTable("ConnectionHistoryCursors", SchemaNames.AppIntegration);

        builder.HasKey(c => c.ConnectionId);
        builder.Property(c => c.ConnectionId).ValueGeneratedNever();

        builder.Property(c => c.Watermark).IsRequired().HasMaxLength(1024);
        builder.Property(c => c.UpdatedOn).IsRequired();

        // A small set, only ever read with its cursor, so a JSON array of ids rather than a join table.
        builder.PrimitiveCollection(c => c.CoveredWorkspaceIds)
            .HasColumnName("CoveredWorkspaceIds")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        // A cursor is meaningless without its connection's stream.
        builder.HasOne<Connection>()
            .WithOne()
            .HasForeignKey<ConnectionHistoryCursor>(c => c.ConnectionId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class SyncRunConfig : IEntityTypeConfiguration<SyncRun>
{
    public void Configure(EntityTypeBuilder<SyncRun> builder)
    {
        builder.ToTable("SyncRuns", SchemaNames.AppIntegration);

        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();

        builder.Property(r => r.ConnectionId).IsRequired();

        builder.Property(r => r.ConnectorType).IsRequired()
            .HasConversion<EnumConverter<Connector>>()
            .HasColumnType("varchar")
            .HasMaxLength(32);

        builder.Property(r => r.Status).IsRequired()
            .HasConversion<EnumConverter<SyncRunStatus>>()
            .HasColumnType("varchar")
            .HasMaxLength(16);

        builder.Property(r => r.TriggerSource).IsRequired()
            .HasConversion<EnumConverter<SyncTriggerSource>>()
            .HasColumnType("varchar")
            .HasMaxLength(16);

        builder.Property(r => r.SyncType).IsRequired()
            .HasConversion<EnumConverter<SyncType>>()
            .HasColumnType("varchar")
            .HasMaxLength(16);

        builder.Property(r => r.StartedAt).IsRequired();
        builder.Property(r => r.FinishedAt);
        builder.Property(r => r.WorkspacesPlanned);
        builder.Property(r => r.WorkspacesSucceeded);
        builder.Property(r => r.WorkspacesFailed);
        builder.Property(r => r.WorkItemsProcessed);
        builder.Property(r => r.ErrorsCount);
        builder.Property(r => r.ErrorMessage).HasMaxLength(2000);
        builder.Property(r => r.DetailsJson);
        builder.Property(r => r.MovedOutWorkItemsRemoved);

        // No FK to Connections — history must survive connection deletion.
        builder.HasIndex(r => r.ConnectionId);
        builder.HasIndex(r => new { r.ConnectionId, r.StartedAt });
        builder.HasIndex(r => new { r.Status, r.StartedAt });
    }
}

public class ExternalIdentityMappingConfig : IEntityTypeConfiguration<ExternalIdentityMapping>
{
    public void Configure(EntityTypeBuilder<ExternalIdentityMapping> builder)
    {
        builder.ToTable("ExternalIdentityMappings", SchemaNames.AppIntegration);

        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        // No FK to Connections, matching SyncRuns: Connection is soft-deletable, so a constraint
        // would not fire on delete anyway, and an admin's mapping decisions outlive the connection
        // that surfaced them.
        builder.Property(m => m.ConnectionId).IsRequired();

        builder.Property(m => m.SystemId).HasMaxLength(ExternalIdentityMapping.SystemIdMaxLength);

        // An admin's decision and a sync write the same row, and the sync checks IsAdminDecided against the copy it
        // loaded: without a token, a decision saved after that load is overwritten by the sync's automatic match.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        builder.Property(m => m.Connector).IsRequired()
            .HasConversion<EnumConverter<Connector>>()
            .HasColumnType("varchar")
            .HasMaxLength(32);

        builder.Property(m => m.ExternalId).IsRequired().HasMaxLength(128);
        builder.Property(m => m.Email).HasMaxLength(256);
        builder.Property(m => m.DisplayName).HasMaxLength(256);
        builder.Property(m => m.Handle).HasMaxLength(256);

        builder.Property(m => m.Status).IsRequired()
            .HasConversion<EnumConverter<ExternalIdentityMappingStatus>>()
            .HasColumnType("varchar")
            .HasMaxLength(16);

        builder.Property(m => m.LastSeen).IsRequired();

        // One row per identity per outside system, whichever connections reach it. The sync upserts
        // against this key on every run.
        builder.HasIndex(m => new { m.Connector, m.SystemId, m.ExternalId })
            .IsUnique()
            .HasFilter("[SystemId] IS NOT NULL");

        // A row recorded before its connection knew its system is unique per connection until it is
        // keyed by system.
        builder.HasIndex(m => new { m.ConnectionId, m.ExternalId })
            .IsUnique()
            .HasFilter("[SystemId] IS NULL");

        // Drives the review queue (unmapped first, most recently seen first).
        builder.HasIndex(m => new { m.Connector, m.SystemId, m.Status });

        builder.HasIndex(m => m.EmployeeId);

        // An employee delete must not silently drop the mapping row and let the identity quietly
        // re-resolve to nobody; the row stays and returns to the review queue.
        builder.HasOne(m => m.Employee)
            .WithMany()
            .HasForeignKey(m => m.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
