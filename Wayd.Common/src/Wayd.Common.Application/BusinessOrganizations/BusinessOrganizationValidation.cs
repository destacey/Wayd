using Wayd.Common.Domain.BusinessOrganizations;

namespace Wayd.Common.Application.BusinessOrganizations;

/// <summary>Validation rules the business organization commands and imports share.</summary>
public static class BusinessOrganizationValidation
{
    /// <summary>Requires a code an organization can have, in either case.</summary>
    public static IRuleBuilderOptions<T, string> ValidBusinessOrganizationCode<T>(this IRuleBuilder<T, string> rule) =>
        rule.Must(BusinessOrganizationCode.IsValid).WithMessage("The code must be 2 to 10 letters and digits.");
}
