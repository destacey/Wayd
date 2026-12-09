namespace Wayd.ArchitectureTests.Helpers;

/// <summary>
/// Finds the solution's service folders and test projects on disk for the architecture rules.
/// </summary>
public static class FileSystemHelper
{
    #region Test Project Discovery

    /// <summary>
    /// The <c>.csproj</c> paths under Wayd.Common/tests, each Wayd.Services/*/tests and Wayd.Integrations/tests.
    /// Infrastructure, Web and Tools test projects are not included.
    /// </summary>
    public static List<string> GetAllTestProjectPaths()
    {
        var solutionRoot = AssemblyHelper.GetSolutionRoot();
        var testProjects = new List<string>();

        var commonTests = Path.Combine(solutionRoot, "Wayd.Common", "tests");
        if (Directory.Exists(commonTests))
        {
            testProjects.AddRange(Directory.GetFiles(commonTests, "*.csproj", SearchOption.AllDirectories));
        }

        var servicesRoot = Path.Combine(solutionRoot, "Wayd.Services");
        if (Directory.Exists(servicesRoot))
        {
            var serviceFolders = Directory.GetDirectories(servicesRoot);
            foreach (var serviceFolder in serviceFolders)
            {
                var testsFolder = Path.Combine(serviceFolder, "tests");
                if (Directory.Exists(testsFolder))
                {
                    testProjects.AddRange(Directory.GetFiles(testsFolder, "*.csproj", SearchOption.AllDirectories));
                }
            }
        }

        var integrationsTests = Path.Combine(solutionRoot, "Wayd.Integrations", "tests");
        if (Directory.Exists(integrationsTests))
        {
            testProjects.AddRange(Directory.GetFiles(integrationsTests, "*.csproj", SearchOption.AllDirectories));
        }

        return testProjects;
    }

    /// <summary>
    /// Gets all service test project paths (from Wayd.Services/*/tests).
    /// </summary>
    public static List<string> GetServiceTestProjects()
    {
        var solutionRoot = AssemblyHelper.GetSolutionRoot();
        var testProjects = new List<string>();
        var servicesRoot = Path.Combine(solutionRoot, "Wayd.Services");

        if (!Directory.Exists(servicesRoot))
        {
            return testProjects;
        }

        var serviceFolders = Directory.GetDirectories(servicesRoot);
        foreach (var serviceFolder in serviceFolders)
        {
            var testsFolder = Path.Combine(serviceFolder, "tests");
            if (Directory.Exists(testsFolder))
            {
                testProjects.AddRange(Directory.GetFiles(testsFolder, "*.csproj", SearchOption.AllDirectories));
            }
        }

        return testProjects;
    }

    /// <summary>
    /// Gets all integration test project paths (from Wayd.Integrations/tests).
    /// </summary>
    public static List<string> GetIntegrationTestProjects()
    {
        var solutionRoot = AssemblyHelper.GetSolutionRoot();
        var testProjects = new List<string>();
        var integrationsTests = Path.Combine(solutionRoot, "Wayd.Integrations", "tests");

        if (!Directory.Exists(integrationsTests))
        {
            return testProjects;
        }

        testProjects.AddRange(Directory.GetFiles(integrationsTests, "*.csproj", SearchOption.AllDirectories));
        return testProjects;
    }

    #endregion

    #region Service Discovery

    /// <summary>
    /// Gets all service directories (Wayd.Services/Wayd.*).
    /// </summary>
    public static List<string> GetServiceDirectories()
    {
        var solutionRoot = AssemblyHelper.GetSolutionRoot();
        var servicesRoot = Path.Combine(solutionRoot, "Wayd.Services");

        if (!Directory.Exists(servicesRoot))
        {
            return [];
        }

        return Directory.GetDirectories(servicesRoot)
            .Where(d => Path.GetFileName(d).StartsWith("Wayd."))
            .ToList();
    }

    /// <summary>
    /// The service directories that Wayd.slnx references, leaving out folders left on disk by another branch.
    /// </summary>
    public static List<string> GetSolutionServiceDirectories()
    {
        var solutionRoot = AssemblyHelper.GetSolutionRoot();
        var slnxPath = Path.Combine(solutionRoot, "Wayd.slnx");
        var slnxContent = File.ReadAllText(slnxPath);

        return GetServiceDirectories()
            .Where(d =>
            {
                var serviceName = Path.GetFileName(d);
                return slnxContent.Contains($"Wayd.Services/{serviceName}/");
            })
            .ToList();
    }

    #endregion

    #region Folder Structure Helpers

    /// <summary>
    /// Gets the 'src' folder path for a given service.
    /// </summary>
    public static string GetServiceSrcFolder(string serviceDirectory)
    {
        return Path.Combine(serviceDirectory, "src");
    }

    /// <summary>
    /// Gets the 'tests' folder path for a given service.
    /// </summary>
    public static string GetServiceTestsFolder(string serviceDirectory)
    {
        return Path.Combine(serviceDirectory, "tests");
    }

    /// <summary>
    /// Checks if a directory exists and is not empty.
    /// </summary>
    public static bool DirectoryExistsAndNotEmpty(string path)
    {
        return Directory.Exists(path) && Directory.EnumerateFileSystemEntries(path).Any();
    }

    #endregion
}
