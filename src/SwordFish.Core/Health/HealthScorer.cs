using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Health;

/// <summary>
/// Turns scan results into a 0-100 score. Every deduction is listed as a factor, so the score
/// is never a black box. The weights are deliberately simple and easy to tune.
/// </summary>
public static class HealthScorer
{
    private const long GiB = 1024L * 1024 * 1024;

    public static HealthReport Score(HealthInputs inputs)
    {
        var factors = new List<HealthFactor>();

        foreach (var drive in inputs.Drives)
        {
            var free = drive.FreeFraction;
            var label = $"Drive {drive.Name.TrimEnd('\\')}";
            if (free < 0.10)
            {
                factors.Add(new("Storage", $"{label} is almost full ({free:P0} free)", 25, HealthImpact.Major,
                    "Windows slows down and updates fail when the system drive has under 10% free. Clean up junk files or move large files."));
            }
            else if (free < 0.20)
            {
                factors.Add(new("Storage", $"{label} is getting full ({free:P0} free)", 10, HealthImpact.Minor,
                    "Keep at least 20% free for updates and virtual memory."));
            }
            else
            {
                factors.Add(new("Storage", $"{label} has plenty of space ({free:P0} free)", 0, HealthImpact.Good));
            }
        }

        var load = inputs.Memory.LoadFraction;
        if (load > 0.90)
        {
            factors.Add(new("Memory", $"Memory is {load:P0} used", 15, HealthImpact.Major,
                "Close apps you aren't using, or reduce startup apps."));
        }
        else if (load > 0.80)
        {
            factors.Add(new("Memory", $"Memory is {load:P0} used", 5, HealthImpact.Minor,
                "Memory pressure is high; consider disabling heavy startup apps."));
        }
        else
        {
            factors.Add(new("Memory", $"Memory is {load:P0} used", 0, HealthImpact.Good));
        }

        if (inputs.EnabledStartupItems > 15)
        {
            factors.Add(new("Startup", $"{inputs.EnabledStartupItems} apps start with Windows", 10, HealthImpact.Major,
                "Disable apps you don't need at sign-in to boot faster."));
        }
        else if (inputs.EnabledStartupItems > 8)
        {
            factors.Add(new("Startup", $"{inputs.EnabledStartupItems} apps start with Windows", 5, HealthImpact.Minor,
                "Review the startup list for apps you rarely use."));
        }
        else
        {
            factors.Add(new("Startup", $"{inputs.EnabledStartupItems} apps start with Windows", 0, HealthImpact.Good));
        }

        if (inputs.BrokenStartupItems > 0)
        {
            factors.Add(new("Startup", $"{inputs.BrokenStartupItems} startup entries point to missing programs", 3, HealthImpact.Minor,
                "These entries do nothing and can be removed."));
        }

        var junkGb = (double)inputs.ReclaimableJunkBytes / GiB;
        if (inputs.ReclaimableJunkBytes > 5 * GiB)
        {
            factors.Add(new("Junk files", $"{junkGb:0.0} GB of junk files can be cleaned", 10, HealthImpact.Major,
                "Temporary files and caches are using a lot of space."));
        }
        else if (inputs.ReclaimableJunkBytes > 1 * GiB)
        {
            factors.Add(new("Junk files", $"{junkGb:0.0} GB of junk files can be cleaned", 5, HealthImpact.Minor));
        }
        else
        {
            factors.Add(new("Junk files", $"{junkGb:0.00} GB of junk files", 0, HealthImpact.Good));
        }

        if (inputs.RegistryFindings > 50)
        {
            factors.Add(new("Registry", $"{inputs.RegistryFindings} stale registry entries", 5, HealthImpact.Minor,
                "Leftovers from uninstalled apps. Harmless on their own, but they clutter Settings > Apps."));
        }
        else if (inputs.RegistryFindings > 0)
        {
            factors.Add(new("Registry", $"{inputs.RegistryFindings} stale registry entries", 2, HealthImpact.Minor));
        }
        else
        {
            factors.Add(new("Registry", "No stale registry entries found", 0, HealthImpact.Good));
        }

        if (inputs.PendingRebootReasons.Count > 0)
        {
            factors.Add(new("Updates", "A restart is pending", 5, HealthImpact.Minor, string.Join(" ", inputs.PendingRebootReasons)));
        }

        if (inputs.Uptime > TimeSpan.FromDays(7))
        {
            factors.Add(new("Uptime", $"Running for {(int)inputs.Uptime.TotalDays} days without a restart", 5, HealthImpact.Minor,
                "A restart clears leaked memory and applies pending updates."));
        }

        var score = Math.Clamp(100 - factors.Sum(f => f.Penalty), 0, 100);
        return new HealthReport(score, GradeFor(score), factors);
    }

    public static string GradeFor(int score) => score switch
    {
        >= 90 => "Excellent",
        >= 75 => "Good",
        >= 55 => "Fair",
        _ => "Needs attention",
    };
}
