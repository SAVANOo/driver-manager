using System.Security.Principal;

namespace DriverManager.Core.Security;

/// <summary>
/// Checks Windows UAC elevation using <see cref="WindowsPrincipal"/>.
/// </summary>
public sealed class WindowsPrivilegeChecker : IPrivilegeChecker
{
    /// <summary>
    /// Executes the is administrator operation.
    /// </summary>
    public bool IsAdministrator()
    {
        using WindowsIdentity identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
