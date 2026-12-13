using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wayd.Common.Domain.FeatureManagement;
using Wayd.Common.Domain.ModuleManagement;

namespace Wayd.Infrastructure.Persistence.Configuration;

/// <summary>Maps <see cref="FeatureFlag"/> to <c>FeatureManagement.FeatureFlags</c>, unique by name.</summary>
public class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlag>
{
    public void Configure(EntityTypeBuilder<FeatureFlag> builder)
    {
        builder.ToTable(name: "FeatureFlags", SchemaNames.FeatureManagement);

        builder.HasKey(f => f.Id);

        builder.HasIndex(f => f.Name)
            .IsUnique();

        builder.Property(f => f.Name)
            .IsRequired()
            .HasMaxLength(128);

        builder.Property(f => f.DisplayName)
            .IsRequired()
            .HasMaxLength(FeatureFlag.DisplayNameMaxLength);

        builder.Property(f => f.Description)
            .HasMaxLength(FeatureFlag.DescriptionMaxLength);

        builder.Property(f => f.IsEnabled)
            .IsRequired();

        builder.Property(f => f.IsArchived)
            .IsRequired();

        builder.Property(f => f.Module)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(32);

        builder.Property(f => f.FiltersJson)
            .HasColumnType("nvarchar(max)");
    }
}

/// <summary>
/// Maps <see cref="ModuleSwitch"/> to <c>FeatureManagement.ModuleSwitches</c>, unique by name. The id is derived
/// from the name, never generated.
/// </summary>
public class ModuleSwitchConfiguration : IEntityTypeConfiguration<ModuleSwitch>
{
    public void Configure(EntityTypeBuilder<ModuleSwitch> builder)
    {
        builder.ToTable(name: "ModuleSwitches", SchemaNames.FeatureManagement);

        builder.HasKey(m => m.Id);

        builder.Property(m => m.Id)
            .ValueGeneratedNever();

        builder.HasIndex(m => m.Name)
            .IsUnique();

        builder.Property(m => m.Name)
            .IsRequired()
            .HasMaxLength(ModuleSwitch.NameMaxLength);

        builder.Property(m => m.IsEnabled)
            .IsRequired();
    }
}
