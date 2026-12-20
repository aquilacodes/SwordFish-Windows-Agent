using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Health;

/// <summary>Reads the registry markers Windows sets when a restart is needed to finish an update.</summary>
public sealed class PendingRebootDetector(IRegistryReader registry)
{
    internal const string CbsRebootPending = @"Software\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending";
    internal const string WindowsUpdateRebootRequired = @"Software\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired";
    internal const string SessionManager = @"System\CurrentControlSet\Control\Session Manager";

    public IReadOnlyList<string> GetReasons()
    {
        var reasons = new List<string>();
        if (registry.KeyExists(Hive.LocalMachine, CbsRebootPending))
        {
            reasons.Add("A Windows component update is waiting for a restart.");
        }

        if (registry.KeyExists(Hive.LocalMachine, WindowsUpdateRebootRequired))
        {
            reasons.Add("Windows Update needs a restart to finish installing.");
        }

        if (registry.GetValue(Hive.LocalMachine, SessionManager, "PendingFileRenameOperations") is string[] { Length: > 0 })
        {
            reasons.Add("Files are waiting to be replaced at the next restart.");
        }

        return reasons;
    }
}
