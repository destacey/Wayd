using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Extensions;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// A name the organization gives a level of the business tree, such as Division or Department. It describes the business
/// organizations that carry it; nothing depends on it, including how deep they sit.
/// </summary>
/// <remarks>
/// One in use is deactivated rather than deleted: it stops being offered and keeps describing the organizations that
/// have it.
/// </remarks>
public sealed class BusinessOrganizationLevelLabel : BaseAuditableEntity
{
    /// <summary>The longest name a label holds.</summary>
    public const int NameMaxLength = 64;

    /// <summary>The longest description a label holds.</summary>
    public const int DescriptionMaxLength = 512;

    private string _name = default!;
    private string? _description;

    private BusinessOrganizationLevelLabel() { }

    private BusinessOrganizationLevelLabel(string name, string? description, int order)
    {
        Name = name;
        Description = description;
        Order = order;
        IsActive = true;
    }

    /// <summary>
    /// Defines a label. Whether another label already has the name is the caller's to check.
    /// </summary>
    public static Result<BusinessOrganizationLevelLabel> Create(string name, string? description, int order, EventActor actor, Instant timestamp)
    {
        var error = ValidateDetails(name, description);
        if (error is not null)
            return Result.Failure<BusinessOrganizationLevelLabel>(error);

        var label = new BusinessOrganizationLevelLabel(name, description, order);
        label.AddDomainEvent(new BusinessOrganizationLevelLabelCreatedEvent(label.Id, label.Name, label.Description, order, actor, timestamp));

        return label;
    }

    /// <summary>What the label is called. Unique, ignoring case.</summary>
    public string Name
    {
        get => _name;
        private set => _name = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    }

    /// <summary>What the label is for.</summary>
    public string? Description
    {
        get => _description;
        private set => _description = value.NullIfWhiteSpacePlusTrim();
    }

    /// <summary>Its position in the list, lowest first.</summary>
    public int Order { get; private set; }

    /// <summary>Whether it is offered to organizations that do not have it.</summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// Changes the name and description. Whether another label already has the name is the caller's to check.
    /// Raises nothing when nothing changed.
    /// </summary>
    public Result UpdateDetails(string name, string? description, EventActor actor, Instant timestamp)
    {
        var error = ValidateDetails(name, description);
        if (error is not null)
            return Result.Failure(error);

        var previousName = Name;
        var previousDescription = Description;

        Name = name;
        Description = description;

        if (Name != previousName || Description != previousDescription)
            AddDomainEvent(new BusinessOrganizationLevelLabelDetailsUpdatedEvent(Id, Name, Description, previousName, previousDescription, actor, timestamp));

        return Result.Success();
    }

    /// <summary>Offers the label again.</summary>
    public Result Activate(EventActor actor, Instant timestamp)
    {
        if (IsActive)
            return Result.Failure("This label is already active.");

        IsActive = true;
        AddDomainEvent(new BusinessOrganizationLevelLabelActivatedEvent(Id, actor, timestamp));

        return Result.Success();
    }

    /// <summary>Stops offering the label. Organizations that have it keep it.</summary>
    public Result Deactivate(EventActor actor, Instant timestamp)
    {
        if (!IsActive)
            return Result.Failure("This label is already inactive.");

        IsActive = false;
        AddDomainEvent(new BusinessOrganizationLevelLabelDeactivatedEvent(Id, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that the label is being deleted. Whether any organization has it is the caller's to check first; the caller
    /// then removes it.
    /// </summary>
    public void Delete(EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(actor, nameof(actor));
        AddDomainEvent(new BusinessOrganizationLevelLabelDeletedEvent(Id, Name, actor, timestamp));
    }

    /// <summary>
    /// Puts the labels in the given order, numbering them from zero. Each label whose position changed raises
    /// its own event.
    /// </summary>
    /// <param name="labels">Every label.</param>
    /// <param name="orderedIds">The same labels' ids, each exactly once, in their new order.</param>
    public static Result Reorder(IReadOnlyCollection<BusinessOrganizationLevelLabel> labels, IReadOnlyList<Guid> orderedIds, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(labels, nameof(labels));
        Guard.Against.Null(orderedIds, nameof(orderedIds));

        var byId = labels.ToDictionary(c => c.Id);
        if (orderedIds.Count != byId.Count || orderedIds.Distinct().Count() != orderedIds.Count || !orderedIds.All(byId.ContainsKey))
            return Result.Failure("The new order must list every label exactly once.");

        for (var position = 0; position < orderedIds.Count; position++)
        {
            var label = byId[orderedIds[position]];
            if (label.Order == position)
                continue;

            var from = label.Order;
            label.Order = position;
            label.AddDomainEvent(new BusinessOrganizationLevelLabelReorderedEvent(label.Id, from, position, actor, timestamp));
        }

        return Result.Success();
    }

    private static string? ValidateDetails(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "A label needs a name.";
        if (name.Trim().Length > NameMaxLength)
            return $"A label name can be at most {NameMaxLength} characters.";
        if (description?.Trim().Length > DescriptionMaxLength)
            return $"A label description can be at most {DescriptionMaxLength} characters.";

        return null;
    }
}
