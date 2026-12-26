using Ardalis.GuardClauses;
using CSharpFunctionalExtensions;
using NodaTime;
using Wayd.Common.Domain.Data;
using Wayd.Common.Domain.Events.BusinessOrganizations;
using Wayd.Common.Extensions;

namespace Wayd.Common.Domain.BusinessOrganizations;

/// <summary>
/// A kind of business organization the company defines, such as Division or Function. It describes the business
/// organizations that carry it; nothing depends on it, including how deep they sit.
/// </summary>
/// <remarks>
/// One in use is deactivated rather than deleted: it stops being offered and keeps describing the organizations that
/// have it.
/// </remarks>
public sealed class BusinessOrganizationType : BaseAuditableEntity
{
    /// <summary>The longest name a type holds.</summary>
    public const int NameMaxLength = 64;

    /// <summary>The longest description a type holds.</summary>
    public const int DescriptionMaxLength = 512;

    private string _name = default!;
    private string? _description;

    private BusinessOrganizationType() { }

    private BusinessOrganizationType(string name, string? description, int order)
    {
        Name = name;
        Description = description;
        Order = order;
        IsActive = true;
    }

    /// <summary>
    /// Defines a type. Whether another type already has the name is the caller's to check.
    /// </summary>
    public static Result<BusinessOrganizationType> Create(string name, string? description, int order, EventActor actor, Instant timestamp)
    {
        var error = ValidateDetails(name, description);
        if (error is not null)
            return Result.Failure<BusinessOrganizationType>(error);

        var type = new BusinessOrganizationType(name, description, order);
        type.AddDomainEvent(new BusinessOrganizationTypeCreatedEvent(type.Id, type.Name, type.Description, order, actor, timestamp));

        return type;
    }

    /// <summary>What the type is called. Unique, ignoring case.</summary>
    public string Name
    {
        get => _name;
        private set => _name = Guard.Against.NullOrWhiteSpace(value, nameof(Name)).Trim();
    }

    /// <summary>What the type is for.</summary>
    public string? Description
    {
        get => _description;
        private set => _description = value.NullIfWhiteSpacePlusTrim();
    }

    /// <summary>Its position in the list, from 1, lowest first.</summary>
    public int Order { get; private set; }

    /// <summary>Whether it is offered to organizations that do not have it.</summary>
    public bool IsActive { get; private set; }

    /// <summary>
    /// Changes the name and description. Whether another type already has the name is the caller's to check.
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
            AddDomainEvent(new BusinessOrganizationTypeDetailsUpdatedEvent(Id, Name, Description, previousName, previousDescription, actor, timestamp));

        return Result.Success();
    }

    /// <summary>Offers the type again.</summary>
    public Result Activate(EventActor actor, Instant timestamp)
    {
        if (IsActive)
            return Result.Failure("This organization type is already active.");

        IsActive = true;
        AddDomainEvent(new BusinessOrganizationTypeActivatedEvent(Id, actor, timestamp));

        return Result.Success();
    }

    /// <summary>Stops offering the type. Organizations that have it keep it.</summary>
    public Result Deactivate(EventActor actor, Instant timestamp)
    {
        if (!IsActive)
            return Result.Failure("This organization type is already inactive.");

        IsActive = false;
        AddDomainEvent(new BusinessOrganizationTypeDeactivatedEvent(Id, actor, timestamp));

        return Result.Success();
    }

    /// <summary>
    /// Records that the type is being deleted. Whether any organization has it is the caller's to check first; the caller
    /// then removes it.
    /// </summary>
    public void Delete(EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(actor, nameof(actor));
        AddDomainEvent(new BusinessOrganizationTypeDeletedEvent(Id, Name, actor, timestamp));
    }

    /// <summary>
    /// Puts the types in the given order, numbering them from one. Each type whose position changed raises
    /// its own event.
    /// </summary>
    /// <param name="types">Every type.</param>
    /// <param name="orderedIds">The same types' ids, each exactly once, in their new order.</param>
    public static Result Reorder(IReadOnlyCollection<BusinessOrganizationType> types, IReadOnlyList<Guid> orderedIds, EventActor actor, Instant timestamp)
    {
        Guard.Against.Null(types, nameof(types));
        Guard.Against.Null(orderedIds, nameof(orderedIds));

        var byId = types.ToDictionary(c => c.Id);
        if (orderedIds.Count != byId.Count || orderedIds.Distinct().Count() != orderedIds.Count || !orderedIds.All(byId.ContainsKey))
            return Result.Failure("The new order must list every organization type exactly once.");

        for (var position = 1; position <= orderedIds.Count; position++)
        {
            var type = byId[orderedIds[position - 1]];
            if (type.Order == position)
                continue;

            var from = type.Order;
            type.Order = position;
            type.AddDomainEvent(new BusinessOrganizationTypeReorderedEvent(type.Id, from, position, actor, timestamp));
        }

        return Result.Success();
    }

    private static string? ValidateDetails(string name, string? description)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "An organization type needs a name.";
        if (name.Trim().Length > NameMaxLength)
            return $"An organization type name can be at most {NameMaxLength} characters.";
        if (description?.Trim().Length > DescriptionMaxLength)
            return $"An organization type description can be at most {DescriptionMaxLength} characters.";

        return null;
    }
}
