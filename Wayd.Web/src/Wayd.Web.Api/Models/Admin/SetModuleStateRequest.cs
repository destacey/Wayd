namespace Wayd.Web.Api.Models.Admin;

/// <summary>Turns a module on or off for the whole organization.</summary>
public sealed record SetModuleStateRequest
{
    /// <summary>Whether the module should be on.</summary>
    public bool IsEnabled { get; set; }
}
