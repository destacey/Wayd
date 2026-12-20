using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wayd.Common.Domain.Kpis;
using Wayd.Common.Domain.Metrics;

namespace Wayd.Infrastructure.Persistence.Configuration;

/// <summary>
/// Maps <see cref="MetricSet"/> to <c>Kpis.MetricSets</c>: one row per record that has saved a metric set of its
/// own, whatever kind of record it is.
/// </summary>
public class MetricSetConfiguration : IEntityTypeConfiguration<MetricSet>
{
    // Enums by name, so a renumbered enum cannot change what a stored set means.
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <inheritdoc/>
    public void Configure(EntityTypeBuilder<MetricSet> builder)
    {
        builder.ToTable("MetricSets", SchemaNames.Kpis);

        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.HasIndex(s => new { s.SubjectType, s.SubjectId }).IsUnique();

        builder.Property(s => s.SubjectType).IsRequired()
            .HasColumnType("varchar")
            .HasMaxLength(KpiSubjectTypeDescriptor.KeyMaxLength);

        // No foreign key: the record lives in a different table per subject type, such as Organization's teams.
        builder.Property(s => s.SubjectId).IsRequired();

        // Read and written whole: the set is replaced on every save and never queried inside.
        builder.Property(s => s.Metrics)
            .IsRequired()
            .HasColumnType("nvarchar(max)")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<List<MetricChoice>>(v, JsonOptions) ?? new List<MetricChoice>(),
                new ValueComparer<IReadOnlyList<MetricChoice>>(
                    (a, b) => a!.SequenceEqual(b!),
                    v => v.Aggregate(0, (hash, c) => HashCode.Combine(hash, c.GetHashCode())),
                    v => v.ToList()));

        // Two saves at once collide here rather than the second silently undoing the first.
        builder.Property<byte[]>("RowVersion").IsRowVersion();
    }
}
