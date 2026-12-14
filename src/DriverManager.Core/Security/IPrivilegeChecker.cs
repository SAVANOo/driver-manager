namespace DriverManager.Core.Security;

/// <summary>
/// Checks whether the current process has elevated Windows Administrator privileges.
/// </summary>
public interface IPrivilegeChecker
{
    /// <summary>
    /// Executes the is administrator operation.
    /// </summary>
    bool IsAdministrator();
}
