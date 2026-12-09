using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.Scoring;
using Wayd.ProjectPortfolioManagement.Domain.Models.StrategicInitiatives;

namespace Wayd.ProjectPortfolioManagement.Application;

public interface IProjectPortfolioManagementDbContext : IWaydDbContext
{
    DbSet<ExpenditureCategory> ExpenditureCategories { get; }
    DbSet<ProjectPortfolio> Portfolios { get; }
    DbSet<Program> Programs { get; }
    DbSet<Project> Projects { get; }
    DbSet<ProjectDeliverable> ProjectDeliverables { get; }
    DbSet<ProjectDeliverableTask> ProjectDeliverableTasks { get; }
    DbSet<ProjectHealthCheck> ProjectHealthChecks { get; }
    DbSet<ProjectScore> ProjectScores { get; }
    DbSet<ProjectStatusHistory> ProjectStatusHistory { get; }
    DbSet<ProjectTask> ProjectTasks { get; }
    DbSet<ProjectTaskDependency> ProjectTaskDependencies { get; }
    DbSet<PpmTeam> PpmTeams { get; }
    DbSet<StrategicTheme> PpmStrategicThemes { get; }
    DbSet<StrategicInitiative> StrategicInitiatives { get; }
    DbSet<ProjectLifecycle> ProjectLifecycles { get; }
    DbSet<ProjectStage> ProjectStages { get; }

    /// <summary>Opens a transaction over several saves; see <see cref="IUnitOfWork"/>.</summary>
    Task<IUnitOfWork> BeginUnitOfWork(CancellationToken cancellationToken);

    /// <summary>
    /// Holds an update lock on the project's row until the open unit of work ends, so changes to one project's plan
    /// that depend on the whole plan — a new task's number, the dependency-loop check — take turns. Call it inside
    /// <see cref="BeginUnitOfWork"/> and load the plan after it: under read committed snapshot only a statement that
    /// starts after the lock sees what the previous change saved.
    /// </summary>
    Task LockProjectPlan(Guid projectId, CancellationToken cancellationToken);
}
