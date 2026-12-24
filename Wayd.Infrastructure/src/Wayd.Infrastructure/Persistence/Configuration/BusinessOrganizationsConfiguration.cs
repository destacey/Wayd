using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Infrastructure.Persistence.Configuration;

/// <summary>
/// Maps <see cref="BusinessOrganization"/> to <c>BusinessOrganizations.Organizations</c>.
/// </summary>
public class BusinessOrganizationConfiguration : IEntityTypeConfiguration<BusinessOrganization>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<BusinessOrganization> builder)
    {
        builder.ToTable("Organizations", SchemaNames.BusinessOrganizations);

        builder.HasKey(o => o.Id);
        builder.HasAlternateKey(o => o.Key);

        builder.Property(o => o.Id).ValueGeneratedNever();
        builder.Property(o => o.Key).ValueGeneratedOnAdd();

        builder.HasIndex(o => o.Code).IsUnique();

        // One root, however many instances of the API seed it at once.
        builder.HasIndex(o => o.IsRoot)
            .IsUnique()
            .HasFilter("[IsRoot] = 1");

        builder.Property(o => o.Name).IsRequired().HasMaxLength(BusinessOrganization.NameMaxLength);
        builder.Property(o => o.Code).IsRequired()
            .HasConversion(c => c.Value, v => new BusinessOrganizationCode(v))
            .HasColumnType("varchar")
            .HasMaxLength(BusinessOrganizationCode.MaxLength);
        builder.Property(o => o.Description).HasMaxLength(BusinessOrganization.DescriptionMaxLength);
        builder.Property(o => o.IsRoot).IsRequired();

        builder.Ignore(o => o.StartsOn);
        builder.Ignore(o => o.EndsOn);

        // Two people editing one organization at once collide here rather than the second silently undoing the first.
        builder.Property<byte[]>("RowVersion").IsRowVersion();

        // Restrict: a label organizations have is deactivated, never deleted.
        builder.HasOne<BusinessOrganizationLevelLabel>()
            .WithMany()
            .HasForeignKey(o => o.LevelLabelId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(o => o.ParentPeriods)
            .WithOne()
            .HasForeignKey(p => p.OrganizationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.ParentPeriods).HasField("_parentPeriods").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// Maps <see cref="BusinessOrganizationParentPeriod"/> to <c>BusinessOrganizations.ParentPeriods</c>.
/// </summary>
public class BusinessOrganizationParentPeriodConfiguration : IEntityTypeConfiguration<BusinessOrganizationParentPeriod>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<BusinessOrganizationParentPeriod> builder)
    {
        builder.ToTable("ParentPeriods", SchemaNames.BusinessOrganizations);

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.HasIndex(p => new { p.OrganizationId, p.DateRange.Start }).IsUnique();
        builder.HasIndex(p => p.ParentId);

        builder.ComplexProperty(p => p.DateRange, options =>
        {
            options.Property(d => d.Start).HasColumnName("Start").IsRequired();
            options.Property(d => d.End).HasColumnName("End");
        });

        // No action: an organization that has been a parent is ended, never deleted.
        builder.HasOne<BusinessOrganization>()
            .WithMany()
            .HasForeignKey(p => p.ParentId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

/// <summary>
/// Maps <see cref="RecordOwnership"/> to <c>BusinessOrganizations.RecordOwnerships</c>: one row per record that has had
/// an owner set, whatever kind of record it is.
/// </summary>
public class RecordOwnershipConfiguration : IEntityTypeConfiguration<RecordOwnership>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<RecordOwnership> builder)
    {
        builder.ToTable("RecordOwnerships", SchemaNames.BusinessOrganizations);

        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.HasIndex(o => new { o.SubjectType, o.SubjectId }).IsUnique();

        builder.Property(o => o.SubjectType).IsRequired()
            .HasColumnType("varchar")
            .HasMaxLength(OwnershipSubjectTypeDescriptor.KeyMaxLength);
        builder.Property(o => o.SubjectAggregateType).IsRequired()
            .HasColumnType("varchar")
            .HasMaxLength(OwnershipSubjectTypeDescriptor.ActivityAggregateTypeMaxLength);

        // No foreign key: the record lives in a different table per subject type, such as Organization's teams.
        builder.Property(o => o.SubjectId).IsRequired();

        builder.HasMany(o => o.Periods)
            .WithOne()
            .HasForeignKey(p => p.OwnershipId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(o => o.Periods).HasField("_periods").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

/// <summary>
/// Maps <see cref="RecordOwnerPeriod"/> to <c>BusinessOrganizations.RecordOwnerPeriods</c>.
/// </summary>
public class RecordOwnerPeriodConfiguration : IEntityTypeConfiguration<RecordOwnerPeriod>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<RecordOwnerPeriod> builder)
    {
        builder.ToTable("RecordOwnerPeriods", SchemaNames.BusinessOrganizations);

        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).ValueGeneratedNever();

        builder.HasIndex(p => new { p.OwnershipId, p.DateRange.Start }).IsUnique();
        builder.HasIndex(p => p.OrganizationId);

        builder.ComplexProperty(p => p.DateRange, options =>
        {
            options.Property(d => d.Start).HasColumnName("Start").IsRequired();
            options.Property(d => d.End).HasColumnName("End");
        });

        // No action: an organization that has owned a record is ended, never deleted.
        builder.HasOne<BusinessOrganization>()
            .WithMany()
            .HasForeignKey(p => p.OrganizationId)
            .OnDelete(DeleteBehavior.NoAction);
    }
}

/// <summary>
/// Maps <see cref="BusinessOrganizationLevelLabel"/> to <c>BusinessOrganizations.LevelLabels</c>.
/// </summary>
public class BusinessOrganizationLevelLabelConfiguration : IEntityTypeConfiguration<BusinessOrganizationLevelLabel>
{
    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<BusinessOrganizationLevelLabel> builder)
    {
        builder.ToTable("LevelLabels", SchemaNames.BusinessOrganizations);

        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();

        // Two labels cannot share a name; the default collation makes it case-insensitive.
        builder.HasIndex(l => l.Name).IsUnique();

        builder.Property(l => l.Name).IsRequired().HasMaxLength(BusinessOrganizationLevelLabel.NameMaxLength);
        builder.Property(l => l.Description).HasMaxLength(BusinessOrganizationLevelLabel.DescriptionMaxLength);
        builder.Property(l => l.Order).IsRequired();
        builder.Property(l => l.IsActive).IsRequired();
    }
}
