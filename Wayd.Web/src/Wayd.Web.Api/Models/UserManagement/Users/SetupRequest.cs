namespace Wayd.Web.Api.Models.UserManagement.Users;

/// <summary>Creates the first administrator, a local account, during first-run setup and signs it in. Refused once setup has been completed.</summary>
public sealed record SetupRequest
{
    /// <summary>The one-time bootstrap token issued for first-run setup. A refused request leaves the token valid.</summary>
    public string Token { get; set; } = null!;

    /// <summary>The administrator's first name. Required.</summary>
    public string FirstName { get; set; } = null!;

    /// <summary>The administrator's last name. Required.</summary>
    public string LastName { get; set; } = null!;

    /// <summary>The administrator's email address, used to sign in. Required.</summary>
    public string Email { get; set; } = null!;

    /// <summary>The administrator's password: at least 8 characters with an uppercase letter, a lowercase letter and a digit.</summary>
    public string Password { get; set; } = null!;

    /// <summary>
    /// The keys of the modules to turn on; every other module is turned off. Omitted, no module is
    /// changed, which on a new instance leaves every module off. Refused when a chosen module requires one that is not chosen.
    /// </summary>
    public List<string>? Modules { get; set; }
}
