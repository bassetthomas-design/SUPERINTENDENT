using System.Runtime.InteropServices;
using System.Security.Principal;

namespace Virgil.Core;

public sealed class WindowsAdminRightsChecker : IAdminRightsChecker
{
    public bool HasAdminRights()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            return false; // hors Windows, considérer non-admin pour éviter les mauvaises surprises

        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }
}
