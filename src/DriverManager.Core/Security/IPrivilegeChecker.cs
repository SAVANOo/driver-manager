namespace DriverManager.Core.Security;

/// <summary>
/// Checks whether the current process has elevated Windows Administrator privileges.
/// </summary>
public interface IPrivilegeChecker
{
    bool IsAdministrator();
}
