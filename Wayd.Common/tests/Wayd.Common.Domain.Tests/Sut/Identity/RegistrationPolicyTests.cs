using Wayd.Common.Domain.Identity;

namespace Wayd.Common.Domain.Tests.Sut.Identity;

/// <summary>
/// Pins the shape of <see cref="RegistrationPolicy"/>: the employee-record gate and default role carry a value
/// only while auto-registration is enabled, so a "disabled but configured" policy cannot exist.
/// <see cref="RegistrationPolicy.FromFlat"/> builds a disabled policy without its dependent inputs rather than
/// passing them on.
/// </summary>
public sealed class RegistrationPolicyTests
{
    [Fact]
    public void Disabled_HasNoDependentValues()
    {
        // Arrange / Act
        var policy = RegistrationPolicy.Disabled();

        // Assert
        policy.AllowAutoRegistration.Should().BeFalse();
        policy.RequireEmployeeRecord.Should().BeNull();
        policy.DefaultRoleId.Should().BeNull();
    }

    [Fact]
    public void Enabled_ExposesDependentValues()
    {
        // Arrange / Act
        var policy = RegistrationPolicy.Enabled(requireEmployeeRecord: false, defaultRoleId: "role-1");

        // Assert
        policy.AllowAutoRegistration.Should().BeTrue();
        policy.RequireEmployeeRecord.Should().BeFalse();
        policy.DefaultRoleId.Should().Be("role-1");
    }

    [Fact]
    public void Enabled_TrimsRoleId()
    {
        // Arrange / Act — trimming is cosmetic input cleaning, still allowed.
        var policy = RegistrationPolicy.Enabled(requireEmployeeRecord: true, defaultRoleId: "  role-2  ");

        // Assert
        policy.DefaultRoleId.Should().Be("role-2");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Enabled_RejectsMissingRole(string? defaultRoleId)
    {
        // Arrange / Act — the default role is required when enabled; a blank or
        // missing id is a caller error, not something to coerce to null.
        var act = () => RegistrationPolicy.Enabled(requireEmployeeRecord: true, defaultRoleId: defaultRoleId!);

        // Assert
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void FromFlat_WithAutoRegistrationOff_DiscardsDependentInputs()
    {
        // Arrange / Act — even though loosened inputs are supplied, a disabled
        // policy must not surface them.
        var policy = RegistrationPolicy.FromFlat(
            allowAutoRegistration: false,
            requireEmployeeRecord: false,
            defaultRoleId: "role-3");

        // Assert
        policy.AllowAutoRegistration.Should().BeFalse();
        policy.RequireEmployeeRecord.Should().BeNull();
        policy.DefaultRoleId.Should().BeNull();
    }

    [Fact]
    public void FromFlat_WithAutoRegistrationOn_KeepsDependentInputs()
    {
        // Arrange / Act
        var policy = RegistrationPolicy.FromFlat(
            allowAutoRegistration: true,
            requireEmployeeRecord: false,
            defaultRoleId: "role-4");

        // Assert
        policy.AllowAutoRegistration.Should().BeTrue();
        policy.RequireEmployeeRecord.Should().BeFalse();
        policy.DefaultRoleId.Should().Be("role-4");
    }
}
