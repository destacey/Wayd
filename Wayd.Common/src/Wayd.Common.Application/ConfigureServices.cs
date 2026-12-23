using System.Reflection;
using Mapster;
using Mapster.Utils;
using Microsoft.Extensions.DependencyInjection;
using Wayd.Common.Application.Activities;
using Wayd.Common.Application.Dispatching;
using Wayd.Common.Application.Employees.Imports;
using Wayd.Common.Application.Imports;
using Wayd.Common.Application.SystemSettings;
using Wayd.Common.Application.Mapping;

namespace Wayd.Common.Application;

public static class ConfigureServices
{
    public static IServiceCollection AddCommonApplication(this IServiceCollection services)
    {
        var assembly = Assembly.GetExecutingAssembly();

        services.AddValidatorsFromAssembly(assembly);

        // The Wolverine bus behind IDispatcher is registered on the host builder by AddWaydWolverine.
        services.AddScoped<IDispatcher, WolverineDispatcher>();

        // Register import definitions here, not through the IScopedService marker scan: the scan binds an
        // implementation to its first interface only. The registry takes IEnumerable<IImportDefinition>
        // rather than a service provider so Wolverine's codegen can inline it.
        services.AddScoped<IImportPayloadSerializer, ImportPayloadSerializer>();
        services.AddScoped<IImportDefinition, EmployeeImportDefinition>();
        services.AddScoped<IImportDefinition, EmployeeNumberImportDefinition>();
        services.AddScoped<IImportDefinition, Kpis.Imports.KpiImportDefinition>();
        services.AddScoped<IImportDefinition, BusinessOrganizations.Imports.BusinessOrganizationImportDefinition>();
        services.AddScoped<IImportDefinitionRegistry, ImportDefinitionRegistry>();
        services.AddScoped<IActivityLogReader, ActivityLogReader>();
        services.AddScoped(typeof(ISettings<>), typeof(StoredSettings<>));
        services.AddScoped<ISystemCalendar, SystemSettings.General.SystemCalendar>();

        MappingRegistration.Once(assembly, mapping =>
        {
            mapping.Scan(assembly);
            mapping.ScanInheritedTypes(assembly);
        });

        return services;
    }
}
