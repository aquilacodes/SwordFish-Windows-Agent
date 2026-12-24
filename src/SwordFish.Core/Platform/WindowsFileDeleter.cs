using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

public sealed class WindowsFileDeleter : IFileDeleter
{
    public void DeletePermanently(string path) => File.Delete(path);

    /// <summary>
    /// Uses the shell, like File Explorer. Left alone, the shell deletes a file for good when it can't be recycled
    /// (too big for the bin, or a drive without one), even when asked to warn first. So the operation is stopped
    /// unless the shell says this file will be recycled.
    /// </summary>
    public void MoveToRecycleBin(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException();
        }

        var full = Path.GetFullPath(path);
        var sink = new RecycleOnlySink();
        var error = RunShellOperation(full, sink);
        if (sink.CannotRecycle)
        {
            throw new IOException("it doesn't fit in the Recycle Bin, or the bin is off for this drive; use Delete permanently if you're sure");
        }

        if (error is not null || File.Exists(full))
        {
            throw new IOException("Windows could not move it to the Recycle Bin; it may be in use or need administrator rights", error);
        }
    }

    /// <summary>Shell operations need a single-threaded apartment, which background tasks don't have.</summary>
    [SupportedOSPlatform("windows")]
    private static Exception? RunShellOperation(string path, RecycleOnlySink sink)
    {
        Exception? error = null;
        var thread = new Thread(Run);
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return error;

        [SupportedOSPlatform("windows")]
        void Run()
        {
            try
            {
                Recycle(path, sink);
            }
            catch (Exception ex)
            {
                error = ex; // stopping the operation is reported as an error too; the caller works out what happened
            }
        }
    }

    [SupportedOSPlatform("windows")]
    private static void Recycle(string path, RecycleOnlySink sink)
    {
        var operation = (IFileOperation)new FileOperation();
        try
        {
            operation.SetOperationFlags(FofSilent | FofNoConfirmation | FofAllowUndo | FofNoErrorUi | FofxRecycleOnDelete);
            var shellItem = typeof(IShellItem).GUID;
            SHCreateItemFromParsingName(path, 0, in shellItem, out var item);
            operation.DeleteItem(item, sink);
            operation.PerformOperations();
        }
        finally
        {
            Marshal.FinalReleaseComObject(operation);
        }
    }

    private const uint FofSilent = 0x0004;
    private const uint FofNoConfirmation = 0x0010;
    private const uint FofAllowUndo = 0x0040;
    private const uint FofNoErrorUi = 0x0400;
    private const uint FofxRecycleOnDelete = 0x00080000;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, nint bindContext, in Guid interfaceId, out IShellItem item);
}

/// <summary>Stops a delete that would skip the Recycle Bin.</summary>
internal sealed class RecycleOnlySink : IFileOperationProgressSink
{
    private const uint TsfDeleteRecycleIfPossible = 0x80;
    private const int Ok = 0;
    private const int Abort = unchecked((int)0x80004004); // E_ABORT

    public bool CannotRecycle { get; private set; }

    public int PreDeleteItem(uint flags, IShellItem item)
    {
        CannotRecycle = (flags & TsfDeleteRecycleIfPossible) == 0;
        return CannotRecycle ? Abort : Ok;
    }

    public int StartOperations() => Ok;

    public int FinishOperations(int result) => Ok;

    public int PreRenameItem(uint flags, IShellItem item, string? newName) => Ok;

    public int PostRenameItem(uint flags, IShellItem item, string? newName, int result, IShellItem? created) => Ok;

    public int PreMoveItem(uint flags, IShellItem item, IShellItem folder, string? newName) => Ok;

    public int PostMoveItem(uint flags, IShellItem item, IShellItem folder, string? newName, int result, IShellItem? created) => Ok;

    public int PreCopyItem(uint flags, IShellItem item, IShellItem folder, string? newName) => Ok;

    public int PostCopyItem(uint flags, IShellItem item, IShellItem folder, string? newName, int result, IShellItem? created) => Ok;

    public int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem? created) => Ok;

    public int PreNewItem(uint flags, IShellItem folder, string? newName) => Ok;

    public int PostNewItem(uint flags, IShellItem folder, string? newName, string? template, uint attributes, int result, IShellItem? created) => Ok;

    public int UpdateProgress(uint total, uint soFar) => Ok;

    public int ResetTimer() => Ok;

    public int PauseTimer() => Ok;

    public int ResumeTimer() => Ok;
}

[ComImport, Guid("3ad05575-8857-4850-9277-11b85bdb8e09")]
internal class FileOperation;

/// <summary>Only passed around, never called.</summary>
[ComImport, Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItem;

/// <summary>Methods must stay in the order of shobjidl_core.h. The ones SwordFish doesn't call have no parameters here.</summary>
[ComImport, Guid("947aab5f-0a5c-4c13-b4d6-4bf7836fc9f8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFileOperation
{
    void Advise();

    void Unadvise();

    void SetOperationFlags(uint flags);

    void SetProgressMessage();

    void SetProgressDialog();

    void SetProperties();

    void SetOwnerWindow();

    void ApplyPropertiesToItem();

    void ApplyPropertiesToItems();

    void RenameItem();

    void RenameItems();

    void MoveItem();

    void MoveItems();

    void CopyItem();

    void CopyItems();

    void DeleteItem(IShellItem item, IFileOperationProgressSink sink);

    void DeleteItems();

    void NewItem();

    void PerformOperations();
}

[ComImport, Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IFileOperationProgressSink
{
    [PreserveSig] int StartOperations();

    [PreserveSig] int FinishOperations(int result);

    [PreserveSig] int PreRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig] int PostRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string? newName, int result, IShellItem? created);

    [PreserveSig] int PreMoveItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig] int PostMoveItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string? newName, int result, IShellItem? created);

    [PreserveSig] int PreCopyItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig] int PostCopyItem(uint flags, IShellItem item, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string? newName, int result, IShellItem? created);

    [PreserveSig] int PreDeleteItem(uint flags, IShellItem item);

    [PreserveSig] int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem? created);

    [PreserveSig] int PreNewItem(uint flags, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string? newName);

    [PreserveSig] int PostNewItem(uint flags, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string? newName, [MarshalAs(UnmanagedType.LPWStr)] string? template, uint attributes, int result, IShellItem? created);

    [PreserveSig] int UpdateProgress(uint total, uint soFar);

    [PreserveSig] int ResetTimer();

    [PreserveSig] int PauseTimer();

    [PreserveSig] int ResumeTimer();
}
