using System.Runtime.InteropServices;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

/// <param name="ownerWindow">Window that Windows' own prompts appear over. May return 0.</param>
public sealed class WindowsFileDeleter(Func<nint> ownerWindow) : IFileDeleter
{
    public void DeletePermanently(string path) => File.Delete(path);

    /// <summary>
    /// Uses the shell, like File Explorer. If the file can't go to the Recycle Bin (too big for it, or a drive
    /// without one), Windows asks before deleting it for good instead of doing so silently.
    /// </summary>
    public void MoveToRecycleBin(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException();
        }

        var full = Path.GetFullPath(path);
        var code = 0;
        var aborted = false;

        // Shell operations need a single-threaded apartment, which background tasks don't have.
        var thread = new Thread(() =>
        {
            var operation = new ShFileOpStruct
            {
                Window = ownerWindow(),
                Function = FoDelete,
                From = full + '\0', // a list, so it ends with a second null
                Flags = FofAllowUndo | FofNoConfirmation | FofWantNukeWarning | FofSilent | FofNoErrorUi,
            };
            code = SHFileOperation(ref operation);
            aborted = operation.AnyOperationsAborted;
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (aborted)
        {
            throw new IOException("it was not deleted because you cancelled");
        }

        if (code != 0 || File.Exists(full))
        {
            throw new IOException("Windows could not move it to the Recycle Bin; it may be in use or need administrator rights");
        }
    }

    private const uint FoDelete = 3;
    private const ushort FofSilent = 0x0004;
    private const ushort FofNoConfirmation = 0x0010;
    private const ushort FofAllowUndo = 0x0040;
    private const ushort FofNoErrorUi = 0x0400;
    private const ushort FofWantNukeWarning = 0x4000;

    // Default packing matches the 64-bit shell; SwordFish is x64 only.
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ShFileOpStruct
    {
        public nint Window;
        public uint Function;
        public string From;
        public string? To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool AnyOperationsAborted;
        public nint NameMappings;
        public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref ShFileOpStruct operation);
}
