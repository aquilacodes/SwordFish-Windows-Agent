using SwordFish.Core.Abstractions;
using SwordFish.Core.Models;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Actions;

/// <summary>
/// Turns startup apps on and off exactly the way Task Manager does: by writing the
/// StartupApproved flag. The app's own Run entry or shortcut is never touched, so turning it
/// back on always works.
/// </summary>
public sealed class StartupManager(IRegistryReader reader, IRegistryWriter writer, SafeChangeExecutor executor, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public Task<ChangeOutcome> SetEnabledAsync(StartupItem item, bool enabled, CancellationToken cancellationToken = default)
    {
        if (!item.CanToggle)
        {
            throw new InvalidOperationException("RunOnce entries can't be switched on or off.");
        }

        var (hive, keyPath) = ApprovedKey(item);
        var hadValue = reader.GetValue(hive, keyPath, item.EntryName) is not null;
        var plan = new ChangePlan
        {
            Description = $"{(enabled ? "Enable" : "Disable")} \"{item.Name}\" at startup",
            RegistryKeys = [(hive, keyPath)],

            // Fully reversible from the .reg backup, and HKCU changes must work without admin rights.
            RequireRestorePoint = false,
            ExtraUndoReg = hadValue ? null : SafeChangeExecutor.DeleteValuesReg(hive, keyPath, [item.EntryName]),
        };

        return executor.ExecuteAsync(plan, _ =>
        {
            writer.SetBinaryValue(hive, keyPath, item.EntryName, ApprovedValue(enabled, _clock.GetUtcNow()));
            return Task.CompletedTask;
        }, cancellationToken);
    }

    /// <summary>The StartupApproved key Windows reads for this item.</summary>
    public static (Hive Hive, string KeyPath) ApprovedKey(StartupItem item)
    {
        var hive = item.Scope == StartupScope.CurrentUser ? Hive.CurrentUser : Hive.LocalMachine;
        var sub = item.Source switch
        {
            StartupSource.StartupFolder => "StartupFolder",
            StartupSource.RegistryRun when item.Is32Bit => "Run32",
            StartupSource.RegistryRun => "Run",
            _ => throw new InvalidOperationException("RunOnce entries have no StartupApproved key."),
        };
        return (hive, $@"{Scanners.StartupScanner.ApprovedRoot}\{sub}");
    }

    /// <summary>
    /// 12 bytes: 0x02 = enabled, 0x03 = disabled, followed by three zero bytes and, when
    /// disabled, the FILETIME of the moment it was disabled (Task Manager shows this).
    /// </summary>
    public static byte[] ApprovedValue(bool enabled, DateTimeOffset now)
    {
        var value = new byte[12];
        value[0] = enabled ? (byte)0x02 : (byte)0x03;
        if (!enabled)
        {
            BitConverter.TryWriteBytes(value.AsSpan(4), now.UtcDateTime.ToFileTimeUtc());
        }

        return value;
    }
}
