using Microsoft.EntityFrameworkCore;
using Wayd.Common.Domain.Employees;
using Wayd.Common.Domain.Scoring;
using Wayd.Common.Domain.StatusWorkflows;
using Wayd.DemandManagement.Domain.Models;
using Wayd.DemandManagement.Domain.Models.Estimation;
using Wayd.Tests.Shared.Infrastructure;

namespace Wayd.DemandManagement.Application.Tests.Infrastructure;

/// <summary>
/// An in-memory <see cref="IDemandManagementDbContext"/> for handler tests.
/// </summary>
/// <remarks>
/// Queries run as LINQ to objects, so a test here proves a handler's rules, not that EF can translate them;
/// the Testcontainers tests in <c>Wayd.Infrastructure.IntegrationTests</c> cover translation.
/// </remarks>
public sealed class FakeDemandManagementDbContext : IDemandManagementDbContext
{
    private readonly List<IntakeChannel> _channels = [];
    private readonly List<IntakeDesk> _desks = [];
    private readonly List<IntakeRequest> _requests = [];
    private readonly List<IntakeRequestTagCategory> _tagCategories = [];
    private readonly List<IntakeRequestTag> _tags = [];
    private readonly List<Employee> _employees = [];
    private readonly List<StatusTransition> _transitions = [];
    private readonly List<DemandProject> _projects = [];
    private readonly List<DemandProjectDeliverable> _deliverables = [];
    private readonly List<DemandEstimationScale> _estimationScales = [];
    private readonly List<ScoringModelFamily> _scoringModelFamilies = [];
    private readonly List<ScoringModel> _scoringModels = [];

    public DbSet<IntakeChannel> IntakeChannels => _channels.AsDbSet();
    public DbSet<DemandProject> DemandProjects => _projects.AsDbSet();
    public DbSet<DemandProjectDeliverable> DemandProjectDeliverables => _deliverables.AsDbSet();
    public DbSet<DemandEstimationScale> DemandEstimationScales => _estimationScales.AsDbSet();
    public DbSet<IntakeDesk> IntakeDesks => _desks.AsDbSet();
    public DbSet<IntakeRequest> IntakeRequests => _requests.AsDbSet();
    public DbSet<IntakeRequestTagCategory> IntakeRequestTagCategories => _tagCategories.AsDbSet();
    /// <summary>
    /// Every tag: those added with <see cref="AddTags"/>, and those in the seeded categories, picked up on each read
    /// so a test seeding a category need not seed its tags twice.
    /// </summary>
    public DbSet<IntakeRequestTag> IntakeRequestTags
    {
        get
        {
            _tags.AddRange(_tagCategories.SelectMany(c => c.Tags).Where(t => !_tags.Contains(t)).ToList());
            return _tags.AsDbSet();
        }
    }
    public IQueryable<Employee> Employees => _employees.AsDbSet();
    public IQueryable<StatusTransition> IntakeRequestStatusTransitions => _transitions.AsDbSet();
    public IQueryable<ScoringModelFamily> ScoringModelFamilies => _scoringModelFamilies.AsDbSet();
    public IQueryable<ScoringModel> ScoringModels => _scoringModels.AsDbSet();

    /// <summary>
    /// The number of times <see cref="SaveChangesAsync"/> has been called.
    /// </summary>
    public int SaveChangesCallCount { get; private set; }

    /// <summary>
    /// Makes the next save fail as the database would when a row it writes breaks a constraint or was changed
    /// underneath it, which an in-memory save can never do on its own.
    /// </summary>
    public DbUpdateException? FailNextSaveWith { get; set; }

    public Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        SaveChangesCallCount++;
        if (FailNextSaveWith is { } failure)
        {
            FailNextSaveWith = null;
            throw failure;
        }

        return Task.FromResult(0);
    }

    public void AddChannels(params IntakeChannel[] channels) => _channels.AddRange(channels);
    public void AddDesks(params IntakeDesk[] desks) => _desks.AddRange(desks);
    public void AddEmployees(params Employee[] employees) => _employees.AddRange(employees);
    /// <summary>Adds the versions and, once each, the families they belong to.</summary>
    public void AddScoringModels(params ScoringModel[] models)
    {
        _scoringModels.AddRange(models);
        _scoringModelFamilies.AddRange(models.Select(m => m.RequireFamily()).Distinct().Except(_scoringModelFamilies));
    }
    public void AddTagCategories(params IntakeRequestTagCategory[] categories) => _tagCategories.AddRange(categories);

    /// <summary>
    /// Adds tags to the set queries read. Kept apart from <see cref="AddTagCategories"/>: the fake does not see a
    /// category's tags through this set, so a test seeds whichever tags its handler looks up here.
    /// </summary>
    public void AddTags(params IntakeRequestTag[] tags) => _tags.AddRange(tags);
    public void AddProjects(params DemandProject[] projects) => _projects.AddRange(projects);
    public void AddDeliverables(params DemandProjectDeliverable[] deliverables) => _deliverables.AddRange(deliverables);

    public void AddEstimationScales(params DemandEstimationScale[] scales) => _estimationScales.AddRange(scales);

    /// <summary>
    /// Adds requests together with the status history they have recorded so far, as a save would persist it.
    /// </summary>
    public void AddRequests(params IntakeRequest[] requests)
    {
        _requests.AddRange(requests);
        foreach (var request in requests)
            _transitions.AddRange(request.DrainStatusTransitions());
    }

    /// <summary>Adds history entries directly, for requests a faker built without recording any.</summary>
    public void AddStatusTransitions(params StatusTransition[] transitions) => _transitions.AddRange(transitions);
}
