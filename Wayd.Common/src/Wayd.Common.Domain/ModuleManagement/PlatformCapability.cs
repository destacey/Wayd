using System.ComponentModel.DataAnnotations;

namespace Wayd.Common.Domain.ModuleManagement;

/// <summary>
/// A part of the platform a module can declare it needs. The platform is always on, so a requirement on it is
/// shown on the Modules page and never blocks a change.
/// </summary>
public enum PlatformCapability
{
    [Display(Name = "Employees", Description = "The people of the organization, kept by the platform whatever modules are on.", Order = 1)]
    Employees = 1,
}
