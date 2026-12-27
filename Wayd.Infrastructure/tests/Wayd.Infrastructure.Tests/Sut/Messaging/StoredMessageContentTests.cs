using System.Text;
using AwesomeAssertions;
using Wayd.Common.Domain.Authorization;
using Wayd.Common.Domain.Events;
using Wayd.Common.Domain.Events.DemandManagement;
using Wayd.Common.Domain.Events.Discussions;
using Wayd.Common.Domain.Events.Organization;
using Wayd.Common.Domain.Events.Planning.Roadmaps;
using Wayd.Common.Domain.Events.StatusWorkflows;
using Wayd.Infrastructure.Messaging;
using Wolverine.Util;

namespace Wayd.Infrastructure.Tests.Sut.Messaging;

public sealed class StoredMessageContentTests
{
    /// <summary>
    /// The event areas looked at and found to name no private record. An event of any other area that becomes durable
    /// fails the test below until someone decides: list its area here, or in <see cref="StoredMessageContent"/>.
    /// </summary>
    private static readonly string[] _publicAreas =
    [
        "Wayd.Common.Domain.Events.AppIntegration",
        "Wayd.Common.Domain.Events.Planning.EstimationScales",
        "Wayd.Common.Domain.Events.Planning.Iterations",
        "Wayd.Common.Domain.Events.Planning.PlanningIntervalObjectives",
        "Wayd.Common.Domain.Events.Planning.PlanningIntervals",
        "Wayd.Common.Domain.Events.ProductManagement.Incidents",
        "Wayd.Common.Domain.Events.ProjectPortfolioManagement",
        "Wayd.Common.Domain.Events.StrategicManagement",
        "Wayd.Common.Domain.Events.WorkManagement",
    ];

    /// <summary>
    /// The same, one by one, where an area also holds events that can be about a private record.
    /// </summary>
    private static readonly Type[] _publicEvents =
    [
        typeof(TeamCreatedEvent),
        typeof(TeamDetailsUpdatedEvent),
        typeof(TeamActivatedEvent),
        typeof(TeamDeactivatedEvent),
        typeof(EmployeeDeactivatedEvent),
        typeof(WorkflowStatusReclassifiedEvent),
        typeof(WorkflowStatusRenamedEvent),
        typeof(WorkflowStatusAliasChangedEvent),
#pragma warning disable CS0618
        typeof(TeamUpdatedEvent),
#pragma warning restore CS0618
    ];

    private static readonly Type[] _events = [.. typeof(IEvent).Assembly.GetTypes().Where(t => typeof(IEvent).IsAssignableFrom(t) && !t.IsAbstract)];

    [Fact]
    public void AreaOf_IsDecided_ForEveryStoredEvent()
    {
        // Arrange
        var stored = _events.Where(DurableEventRoutes.IsDurableMessageType).ToList();

        // Act
        var undecided = stored.Where(t =>
            StoredMessageContent.AreaOf(t.ToMessageTypeName(), null) is null
            && !_publicAreas.Contains(t.Namespace)
            && !_publicEvents.Contains(t));

        // Assert
        stored.Should().NotBeEmpty();
        undecided.Should().BeEmpty();
    }

    [Theory]
    [InlineData(typeof(IntakeRequestCreatedEventV2), ElevationArea.DemandManagement)]
    [InlineData(typeof(RoadmapCreatedEvent), ElevationArea.Roadmaps)]
    public void AreaOf_HidesEveryEventOfAnAreaWithPrivateRecords(Type anEventOfTheArea, ElevationArea expected)
    {
        // Arrange
        var events = _events.Where(t => t.Namespace == anEventOfTheArea.Namespace);

        // Act
        var areas = events.Select(t => StoredMessageContent.AreaOf(t.ToMessageTypeName(), null)).Distinct();

        // Assert
        areas.Should().Equal(expected);
    }

    [Theory]
    [InlineData(typeof(DiscussionMessagePostedEvent), """{"channelType":"demand.intake-request"}""", ElevationArea.DemandManagement)]
    [InlineData(typeof(DiscussionMessagePostedEvent), """{"ChannelType":"demand.intake-request"}""", ElevationArea.DemandManagement)]
    [InlineData(typeof(DiscussionMessagePostedEvent), """{"channelType":"ppm.project"}""", null)]
    [InlineData(typeof(StatusWorkflowSwitchedEvent), """{"ownerType":"demand.intake-request"}""", ElevationArea.DemandManagement)]
    [InlineData(typeof(StatusWorkflowSwitchedEvent), """{"ownerType":"delivery.release"}""", null)]
    [InlineData(typeof(StatusWorkflowSwitchedEvent), """{"ownerType":1}""", ElevationArea.DemandManagement)]
    [InlineData(typeof(StatusWorkflowSwitchedEvent), "[]", ElevationArea.DemandManagement)]
    [InlineData(typeof(StatusWorkflowSwitchedEvent), "not json", ElevationArea.DemandManagement)]
    [InlineData(typeof(StatusWorkflowSwitchedEvent), "", ElevationArea.DemandManagement)]
    public void AreaOf_GoesByTheRecord_ForAnEventModulesShare(Type sharedEvent, string body, ElevationArea? expected)
    {
        // Act
        var area = StoredMessageContent.AreaOf(sharedEvent.ToMessageTypeName(), Encoding.UTF8.GetBytes(body));

        // Assert
        area.Should().Be(expected);
    }

    [Theory]
    [InlineData("Wayd.Common.Domain.Events.Planning.Iterations.IterationDeletedEvent")]
    [InlineData(null)]
    public void AreaOf_IsNull_ForAnyOtherMessage(string? messageType) =>
        StoredMessageContent.AreaOf(messageType, null).Should().BeNull();
}
