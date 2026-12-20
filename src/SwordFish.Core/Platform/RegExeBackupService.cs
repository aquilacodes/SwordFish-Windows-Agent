using System.Diagnostics;
using System.Runtime.Versioning;
using SwordFish.Core.Abstractions;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Platform;

/// <summary>Backs up registry keys with the built-in <c>reg.exe export</c>.</summary>
[SupportedOSPlatform("windows")]
public sealed class RegExeBackupService : IRegistryBackupService
{
    public async Task<SafetyStepResult> ExportAsync(Hive hive, string keyPath, string destinationFile, CancellationToken cancellationToken = default)
    {
        var fullKey = $@"{hive.ToShortName()}\{keyPath}";
        var (exitCode, error) = await RunAsync(["export", fullKey, destinationFile, "/y", "/reg:64"], cancellationToken).ConfigureAwait(false);
        if (exitCode == 0 && File.Exists(destinationFile))
        {
            return SafetyStepResult.Ok($"Backed up {fullKey}", destinationFile);
        }

        // reg.exe fails on a key that doesn't exist yet (for example a StartupApproved key that
        // Windows has never written). There is nothing to lose, so record an empty backup.
        if (!KeyExists(hive, keyPath))
        {
            await File.WriteAllTextAsync(destinationFile, "Windows Registry Editor Version 5.00\r\n\r\n", cancellationToken).ConfigureAwait(false);
            return SafetyStepResult.Ok($"{fullKey} did not exist yet; nothing to back up", destinationFile);
        }

        return SafetyStepResult.Fail($"reg.exe could not export {fullKey}: {error}");
    }

    public async Task<SafetyStepResult> ImportAsync(string regFile, CancellationToken cancellationToken = default)
    {
        var (exitCode, error) = await RunAsync(["import", regFile, "/reg:64"], cancellationToken).ConfigureAwait(false);
        return exitCode == 0
            ? SafetyStepResult.Ok($"Restored {Path.GetFileName(regFile)}")
            : SafetyStepResult.Fail($"reg.exe could not import {Path.GetFileName(regFile)}: {error}");
    }

    private static bool KeyExists(Hive hive, string keyPath) => new WindowsRegistryReader().KeyExists(hive, keyPath);

    private static async Task<(int ExitCode, string Error)> RunAsync(string[] arguments, CancellationToken cancellationToken)
    {
        var regExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "reg.exe");
        var info = new ProcessStartInfo(regExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        foreach (var argument in arguments)
        {
            info.ArgumentList.Add(argument);
        }

        using var process = Process.Start(info);
        if (process is null)
        {
            return (-1, "Could not start reg.exe.");
        }

        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        await stdout.ConfigureAwait(false);
        return (process.ExitCode, (await stderr.ConfigureAwait(false)).Trim());
    }
}
