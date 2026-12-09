using Wayd.ProjectPortfolioManagement.Domain.Models;
using Wayd.ProjectPortfolioManagement.Domain.Models.StrategicInitiatives;
using Wayd.Tests.Shared;
using Wayd.Tests.Shared.Extensions;

namespace Wayd.ProjectPortfolioManagement.Domain.Tests.Data.Extensions;

/// <summary>
/// Fills a portfolio's child collections directly, bypassing the aggregate's own methods and their rules.
/// </summary>
public static class ProjectPortfolioDataExtensions
{
    /// <summary>
    /// Adds programs, projects, and strategic initiatives to the portfolio. Returns the same portfolio.
    /// </summary>
    public static ProjectPortfolio AddChildren(this ProjectPortfolio portfolio, TestingDateTimeProvider dateTimeProvider, int programCount = 2, int projectCount = 5, int strategicInitiativeCount = 3)
    {
        portfolio.AddPrograms(programCount, dateTimeProvider);
        portfolio.AddProjects(projectCount, dateTimeProvider);
        portfolio.AddStrategicThemes(strategicInitiativeCount, dateTimeProvider);

        return portfolio;
    }

    /// <summary>
    /// Adds <paramref name="count"/> active programs to the portfolio. Returns the same portfolio.
    /// </summary>
    public static ProjectPortfolio AddPrograms(this ProjectPortfolio portfolio, int count, TestingDateTimeProvider dateTimeProvider)
    {
        if (count <= 0) return portfolio;

        var programFaker = new ProgramFaker();

        var programsList = GenericExtensions.GetPrivateHashSet<Program>(portfolio, "_programs");


        // TODO: add logic based on the current status of the portfolio
        for (int i = 0; i < count; i++)
        {
            var program = programFaker.AsActive(dateTimeProvider, portfolio.Id);
            programsList.Add(program);
        }

        return portfolio;
    }

    /// <summary>
    /// Adds <paramref name="count"/> projects to the portfolio: all active except the last, which is proposed.
    /// Returns the same portfolio.
    /// </summary>
    public static ProjectPortfolio AddProjects(this ProjectPortfolio portfolio, int count, TestingDateTimeProvider dateTimeProvider)
    {
        if (count <= 0) return portfolio;

        var projectFaker = new ProjectFaker();

        var projectsList = GenericExtensions.GetPrivateHashSet<Project>(portfolio, "_projects");

        // TODO: add logic based on the current status of the portfolio
        for (int i = 0; i < count - 1; i++)
        {
            var project = projectFaker.AsActive(dateTimeProvider, portfolio.Id);
            projectsList.Add(project);
        }

        var lastProject = projectFaker.AsProposed(dateTimeProvider, portfolio.Id);
        projectsList.Add(lastProject);

        return portfolio;
    }


    /// <summary>
    /// Adds <paramref name="count"/> strategic initiatives (not themes, whatever the name says) to the portfolio:
    /// all active except the last, which is proposed. Returns the same portfolio.
    /// </summary>
    public static ProjectPortfolio AddStrategicThemes(this ProjectPortfolio portfolio, int count, TestingDateTimeProvider dateTimeProvider)
    {
        if (count <= 0) return portfolio;

        var strategicInitiativeFaker = new StrategicInitiativeFaker(dateTimeProvider);

        var strategicInitiativesList = GenericExtensions.GetPrivateHashSet<StrategicInitiative>(portfolio, "_strategicInitiatives");

        // TODO: add logic based on the current status of the portfolio
        for (int i = 0; i < count - 1; i++)
        {
            var strategicInitiative = strategicInitiativeFaker.AsActive(dateTimeProvider, portfolio.Id);
            strategicInitiativesList.Add(strategicInitiative);
        }

        var lastStrategicInitiative = strategicInitiativeFaker.AsProposed(dateTimeProvider, portfolio.Id);
        strategicInitiativesList.Add(lastStrategicInitiative);

        return portfolio;
    }
}
