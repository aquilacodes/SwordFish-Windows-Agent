using System.Text.Json;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Safety;

/// <summary>
/// The only path through which SwordFish is allowed to change the system. Before running a
/// change it creates a restore point and exports every registry key the change touches.
/// If any backup step fails, the change is not run.
/// </summary>
public sealed class SafeChangeExecutor(
    IRestorePointService restorePoints,
    IRegistryBackupService registryBackup,
    string backupRoot,
    TimeProvider? clock = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;

    public string BackupRoot => backupRoot;

    public async Task<ChangeOutcome> ExecuteAsync(ChangePlan plan, Func<CancellationToken, Task> change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(change);

        var folder = Path.Combine(backupRoot, _clock.GetLocalNow().ToString("yyyyMMdd-HHmmss-fff"));
        Directory.CreateDirectory(folder);
        var steps = new List<SafetyStepResult>();

        if (plan.RequireRestorePoint)
        {
            var restore = await restorePoints.CreateAsync($"SwordFish: {plan.Description}", cancellationToken).ConfigureAwait(false);
            steps.Add(restore);
            if (!restore.Succeeded)
            {
                return await FinishAsync(plan, folder, steps, applied: false, $"Restore point could not be created: {restore.Message}").ConfigureAwait(false);
            }
        }

        for (var i = 0; i < plan.RegistryKeys.Count; i++)
        {
            var (hive, keyPath) = plan.RegistryKeys[i];
            var file = Path.Combine(folder, $"{i:D3}-{hive.ToShortName()}-{SafeFileName(keyPath)}.reg");
            var export = await registryBackup.ExportAsync(hive, keyPath, file, cancellationToken).ConfigureAwait(false);
            steps.Add(export);
            if (!export.Succeeded)
            {
                return await FinishAsync(plan, folder, steps, applied: false, $@"Backup of {hive.ToShortName()}\{keyPath} failed: {export.Message}").ConfigureAwait(false);
            }
        }

        if (plan.ExtraUndoReg is not null)
        {
            // Sorts after the numbered exports, so it is imported last.
            await File.WriteAllTextAsync(Path.Combine(folder, "zz-undo-extra.reg"), plan.ExtraUndoReg, System.Text.Encoding.Unicode, cancellationToken).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await change(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return await FinishAsync(plan, folder, steps, applied: false, $"The change failed: {ex.Message}. Backups are in {folder}.").ConfigureAwait(false);
        }

        return await FinishAsync(plan, folder, steps, applied: true, error: null).ConfigureAwait(false);
    }

    private async Task<ChangeOutcome> FinishAsync(ChangePlan plan, string folder, List<SafetyStepResult> steps, bool applied, string? error)
    {
        var manifest = new
        {
            plan.Description,
            CreatedAt = _clock.GetLocalNow(),
            Applied = applied,
            Error = error,
            RegistryKeys = plan.RegistryKeys.Select(k => $@"{k.Hive.ToShortName()}\{k.KeyPath}").ToArray(),
            Steps = steps,
        };
        await File.WriteAllTextAsync(Path.Combine(folder, "manifest.json"), JsonSerializer.Serialize(manifest, JsonOptions)).ConfigureAwait(false);
        return new ChangeOutcome(applied, folder, steps, error);
    }

    /// <summary>Builds .reg content that deletes the given values.</summary>
    public static string DeleteValuesReg(Hive hive, string keyPath, IEnumerable<string> valueNames)
    {
        var root = hive == Hive.CurrentUser ? "HKEY_CURRENT_USER" : "HKEY_LOCAL_MACHINE";
        var lines = new List<string> { "Windows Registry Editor Version 5.00", "", $"[{root}\\{keyPath}]" };
        lines.AddRange(valueNames.Select(n => n.Length == 0 ? "@=-" : $"\"{n.Replace("\\", "\\\\").Replace("\"", "\\\"")}\"=-"));
        return string.Join("\r\n", lines) + "\r\n";
    }

    private static string SafeFileName(string keyPath)
    {
        var name = new string(keyPath.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
        return name.Length > 80 ? name[^80..] : name;
    }
}
