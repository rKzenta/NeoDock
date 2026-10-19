using Microsoft.Win32;
using NeoDock.Core.Platform;

namespace NeoDock.Platform.Windows;

/// <summary>
/// The installer owns the <c>Run</c> value (so uninstall removes it); the on/off switch is the
/// <c>StartupApproved</c> value that Task Manager and Windows Settings use too, so an update never overrides the choice.
/// </summary>
public sealed class RegistryAutoStart : IAutoStart
{
    private const string Name = "NeoDock";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public bool IsEnabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            if (run?.GetValue(Name) == null) return false;

            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            // Windows writes an even first byte (02/06) for enabled and an odd one (03) for disabled.
            return approved?.GetValue(Name) is not byte[] { Length: > 0 } data || (data[0] & 1) == 0;
        }
    }

    public void SetEnabled(bool enabled)
    {
        if (enabled)
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            // Keep the installer's value; only a build that was never installed has to write its own.
            if (run.GetValue(Name) == null)
                run.SetValue(Name, $"\"{Environment.ProcessPath}\" --autostart");
        }

        using var approved = Registry.CurrentUser.CreateSubKey(ApprovedKey);
        var data = new byte[12];
        data[0] = enabled ? (byte)2 : (byte)3;
        approved.SetValue(Name, data, RegistryValueKind.Binary);
    }
}
