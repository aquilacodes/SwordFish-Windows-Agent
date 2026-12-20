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
        var regExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "reg.exe");
        var info = new ProcessStartInfo(regExe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        info.ArgumentList.Add("export");
        info.ArgumentList.Add(fullKey);
        info.ArgumentList.Add(destinationFile);
        info.ArgumentList.Add("/y");
        info.ArgumentList.Add("/reg:64");

        using var process = Process.Start(info);
        if (process is null)
        {
            return SafetyStepResult.Fail("Could not start reg.exe.");
        }

        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        return process.ExitCode == 0 && File.Exists(destinationFile)
            ? SafetyStepResult.Ok($"Backed up {fullKey}", destinationFile)
            : SafetyStepResult.Fail($"reg.exe could not export {fullKey}: {(await stderr.ConfigureAwait(false)).Trim()}");
    }
}
