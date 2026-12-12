using Microsoft.Win32;

namespace Malco.Launcher;

internal static class UninstallEntry
{
    // AppId of packaging\installer\Malco.iss; Inno Setup names the key <AppId>_is1.
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{76D40A9B-231C-4FA4-9274-607E7A9A76E4}_is1";

    public static void SetVersion(InstallRoot root, string version)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(Key, writable: true);
            if (key == null) return;
            var location = key.GetValue("InstallLocation") as string ?? key.GetValue("Inno Setup: App Path") as string;
            if (!IsFor(root, location)) return;
            if (key.GetValue("DisplayVersion") as string == version) return;
            key.SetValue("DisplayName", "Malco " + version);
            key.SetValue("DisplayVersion", version);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException
                                              or System.Security.SecurityException or ArgumentException)
        {
            Log.Write("uninstall entry not updated: " + exception.Message);
        }
    }

    public static bool IsFor(InstallRoot root, string? installLocation) =>
        !string.IsNullOrEmpty(installLocation) &&
        string.Equals(new InstallRoot(installLocation).Root, root.Root, StringComparison.OrdinalIgnoreCase);
}
