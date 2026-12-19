using NodaTime;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Scoring;
using Wayd.Tests.Shared.Data;
using Wayd.Tests.Shared.Extensions;
using Wayd.TestData.Core;

namespace Wayd.Common.Domain.Tests.Data;

/// <summary>
/// Generates a scoring model version 1 together with its family, made through
/// <see cref="ScoringModelFamily.Create"/> so the two agree; the family is <see cref="ScoringModel.Family"/>. Each
/// gets a key of its own, as a save would give them, and the events raised while building them are cleared.
/// </summary>
public sealed class ScoringModelFaker : PrivateConstructorFaker<ScoringModel>
{
    private static readonly Instant Timestamp = Instant.FromUtc(2026, 1, 15, 9, 30);

    internal string? Name { get; set; }
    internal string? Description { get; set; }
    internal int? Key { get; set; }
    internal bool Unsaved { get; set; }

    public ScoringModelFaker()
    {
        CustomInstantiator(f =>
        {
            var family = ScoringModelFamily.Create(Name ?? f.Commerce.ProductName(), Description ?? f.Lorem.Paragraph(),
                EventActor.System, Timestamp);
            var version = family.Versions.Single();
            if (!Unsaved)
            {
                family.SetPrivate(x => x.Key, Key ?? f.Random.Int(1, 10000));
                version.SetPrivate(x => x.Key, f.Random.Int(10001, 20000));
            }

            family.ClearPostPersistenceActions();
            version.ClearPostPersistenceActions();
            return version;
        });
    }
}

public static class ScoringModelFakerExtensions
{
    /// <summary>Gives the family this key.</summary>
    public static ScoringModelFaker WithKey(this ScoringModelFaker faker, int key)
    {
        faker.Key = key;
        return faker;
    }

    /// <summary>
    /// Leaves the family and its version without keys, for a test that saves them to SQL Server, whose identity
    /// columns assign them.
    /// </summary>
    public static ScoringModelFaker AsUnsaved(this ScoringModelFaker faker)
    {
        faker.Unsaved = true;
        return faker;
    }

    /// <summary>Names the family.</summary>
    public static ScoringModelFaker WithName(this ScoringModelFaker faker, string name)
    {
        faker.Name = name;
        return faker;
    }

    /// <summary>Describes the family.</summary>
    public static ScoringModelFaker WithDescription(this ScoringModelFaker faker, string description)
    {
        faker.Description = description;
        return faker;
    }

    private static readonly Instant Timestamp = Instant.FromUtc(2026, 1, 15, 9, 30);

    /// <summary>
    /// Generates a proposed model with the specified scales, criteria, and outputs, built via the
    /// aggregate's own methods so invariants and ordering hold. Criteria reference a scale by name.
    /// The events raised while building it are cleared, so a test sees only what it raises itself.
    /// </summary>
    public static ScoringModel AsProposedWith(
        this ScoringModelFaker faker,
        (string Name, (string Label, decimal Value)[] Levels)[] scales,
        (string Name, string Token, decimal? Weight, string? ScaleName)[] criteria,
        (string Name, string Token, string Formula, bool IsPrimary)[] outputs)
    {
        var model = faker.Generate()
            .WithScales(scales)
            .WithCriteria(criteria)
            .WithOutputs(outputs);
        model.ClearDomainEvents();
        return model;
    }

    /// <summary>
    /// Generates an active model with the specified scales, criteria, and outputs.
    /// </summary>
    public static ScoringModel AsActiveWith(
        this ScoringModelFaker faker,
        (string Name, (string Label, decimal Value)[] Levels)[] scales,
        (string Name, string Token, decimal? Weight, string? ScaleName)[] criteria,
        (string Name, string Token, string Formula, bool IsPrimary)[] outputs)
    {
        var model = faker.AsProposedWith(scales, criteria, outputs);
        model.RequireFamily().ActivateVersion(model.Id, EventActor.System, Timestamp);
        model.ClearDomainEvents();
        return model;
    }

    // The canonical WSJF fixture: an "Impact" scale, the four WSJF criteria rated on it, an intermediate
    // Cost of Delay output, and the primary WSJF output. The conventional worked example for this domain.
    private static readonly (string Name, (string Label, decimal Value)[] Levels)[] WsjfScales =
        [("Impact", [("High", 8m), ("Medium", 5m), ("Low", 1m)])];

    private static readonly (string Name, string Token, decimal? Weight, string? ScaleName)[] WsjfCriteria =
    [
        ("Business Value", "BV", null, "Impact"),
        ("Time Criticality", "TC", null, "Impact"),
        ("Risk Reduction", "RR", null, "Impact"),
        ("Job Size", "JS", null, "Impact")
    ];

    private static readonly (string Name, string Token, string Formula, bool IsPrimary)[] WsjfOutputs =
    [
        ("Cost of Delay", "CoD", "BV + TC + RR", false),
        ("WSJF", "WSJF", "CoD / JS", true)
    ];

    /// <summary>
    /// Generates a complete, valid WSJF model in the Proposed state — scale, four criteria, and the
    /// CoD/WSJF output chain — so tests that just need "a realistic model" don't repeat the fixture.
    /// </summary>
    public static ScoringModel AsProposedWsjf(this ScoringModelFaker faker)
        => faker.AsProposedWith(WsjfScales, WsjfCriteria, WsjfOutputs);

    /// <summary>
    /// Generates the same WSJF model as <see cref="AsProposedWsjf"/>, activated.
    /// </summary>
    public static ScoringModel AsActiveWsjf(this ScoringModelFaker faker)
        => faker.AsActiveWith(WsjfScales, WsjfCriteria, WsjfOutputs);

    /// <summary>
    /// Adds scales (and their levels) to an existing model using the model's own methods.
    /// </summary>
    public static ScoringModel WithScales(
        this ScoringModel model,
        params (string Name, (string Label, decimal Value)[] Levels)[] scales)
    {
        foreach (var (name, levels) in scales)
        {
            var scale = model.AddScale(name, EventActor.System, Timestamp).Value;
            foreach (var (label, value) in levels)
            {
                model.AddScaleLevel(scale.Id, label, value, EventActor.System, Timestamp);
            }
        }
        return model;
    }

    /// <summary>
    /// Adds criteria to an existing model using the model's AddCriterion method, resolving a referenced
    /// scale by name.
    /// </summary>
    public static ScoringModel WithCriteria(
        this ScoringModel model,
        params (string Name, string Token, decimal? Weight, string? ScaleName)[] criteria)
    {
        foreach (var (name, token, weight, scaleName) in criteria)
        {
            Guid? scaleId = scaleName is null
                ? null
                : model.Scales.FirstOrDefault(s => s.Name == scaleName)?.Id;
            model.AddCriterion(name, token, null, weight, scaleId, EventActor.System, Timestamp);
        }
        return model;
    }

    /// <summary>
    /// Adds outputs to an existing model using the model's AddOutput method.
    /// </summary>
    public static ScoringModel WithOutputs(
        this ScoringModel model,
        params (string Name, string Token, string Formula, bool IsPrimary)[] outputs)
    {
        foreach (var (name, token, formula, isPrimary) in outputs)
        {
            model.AddOutput(name, token, formula, isPrimary, EventActor.System, Timestamp);
        }
        return model;
    }
}
