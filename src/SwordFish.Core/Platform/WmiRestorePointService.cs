using System.Management;
using System.Runtime.Versioning;
using SwordFish.Core.Safety;

namespace SwordFish.Core.Platform;

/// <summary>
/// Creates a restore point through WMI (root\default:SystemRestore). Needs administrator
/// rights and System Protection turned on for the system drive.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WmiRestorePointService : IRestorePointService
{
    private const int ModifySettings = 12;
    private const int BeginSystemChange = 100;

    public Task<SafetyStepResult> CreateAsync(string description, CancellationToken cancellationToken = default) =>
        Task.Run(() => Create(description), cancellationToken);

    private static SafetyStepResult Create(string description)
    {
        try
        {
            using var systemRestore = new ManagementClass(new ManagementScope(@"\\.\root\default"), new ManagementPath("SystemRestore"), null);
            using var parameters = systemRestore.GetMethodParameters("CreateRestorePoint");
            parameters["Description"] = description.Length > 256 ? description[..256] : description;
            parameters["RestorePointType"] = ModifySettings;
            parameters["EventType"] = BeginSystemChange;
            using var result = systemRestore.InvokeMethod("CreateRestorePoint", parameters, null);
            var code = Convert.ToUInt32(result?["ReturnValue"] ?? 1u);
            return code switch
            {
                0 => SafetyStepResult.Ok("Restore point created (Windows may reuse one made in the last 24 hours)."),
                0x80070422 => SafetyStepResult.Fail("System Protection is turned off for this PC."),
                _ => SafetyStepResult.Fail($"Windows returned error 0x{code:X8}."),
            };
        }
        catch (ManagementException ex) when (ex.ErrorCode == ManagementStatus.AccessDenied)
        {
            return SafetyStepResult.Fail("Administrator rights are needed to create a restore point.");
        }
        catch (UnauthorizedAccessException)
        {
            return SafetyStepResult.Fail("Administrator rights are needed to create a restore point.");
        }
        catch (Exception ex) when (ex is ManagementException or System.Runtime.InteropServices.COMException)
        {
            return SafetyStepResult.Fail(ex.Message);
        }
    }
}
