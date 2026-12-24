using System.Buffers;
using System.IO.Enumeration;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Microsoft.Win32.SafeHandles;
using SwordFish.Core.Abstractions;

namespace SwordFish.Core.Platform;

public sealed partial class PhysicalFileInventory : IFileInventory
{
    /// <summary>Set on cloud files whose content isn't on this PC. Reading one would download it.</summary>
    private const FileAttributes OnlineOnly = FileAttributes.Offline
                                              | (FileAttributes)0x00040000  // FILE_ATTRIBUTE_RECALL_ON_OPEN
                                              | (FileAttributes)0x00400000; // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS

    public IEnumerable<FileEntry> EnumerateFiles(string root, Func<string, bool> skipDirectory)
    {
        Walker walker;
        try
        {
            walker = new Walker(Path.GetFullPath(root), skipDirectory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            yield break;
        }

        using (walker)
        {
            while (walker.MoveNext())
            {
                yield return walker.Current;
            }
        }
    }

    public FileEntry? Get(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? new FileEntry(file.FullName, file.Length, file.LastWriteTimeUtc) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public string? Hash(string path, long? maxBytes, CancellationToken cancellationToken)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(1024 * 1024);
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0, FileOptions.SequentialScan);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var remaining = maxBytes ?? long.MaxValue;
            while (remaining > 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining));
                if (read == 0)
                {
                    break;
                }

                hash.AppendData(buffer, 0, read);
                remaining -= read;
            }

            return Convert.ToHexString(hash.GetHashAndReset());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    public string? GetIdentity(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            return null;
        }

        try
        {
            using var handle = File.OpenHandle(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return GetFileInformationByHandle(handle, out var info) && info.NumberOfLinks > 1
                ? $"{info.VolumeSerialNumber:X8}-{info.FileIndexHigh:X8}{info.FileIndexLow:X8}"
                : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private sealed class Walker(string root, Func<string, bool> skipDirectory) : FileSystemEnumerator<FileEntry>(root, new EnumerationOptions
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = 0, // decided below: OneDrive folders look like links, and some ordinary folders are marked System
        ReturnSpecialDirectories = false,
    })
    {
        protected override bool ShouldRecurseIntoEntry(ref FileSystemEntry entry) =>
            !IsLink(ref entry) && !skipDirectory(entry.ToFullPath());

        protected override bool ShouldIncludeEntry(ref FileSystemEntry entry) =>
            !entry.IsDirectory && (entry.Attributes & (OnlineOnly | FileAttributes.System)) == 0 && !IsLink(ref entry);

        protected override FileEntry TransformEntry(ref FileSystemEntry entry) =>
            new(entry.ToFullPath(), entry.Length, entry.LastWriteTimeUtc.UtcDateTime);

        /// <summary>One unreadable folder shouldn't end the scan.</summary>
        protected override bool ContinueOnError(int error) => true;

        /// <summary>
        /// Symbolic links and junctions lead elsewhere, so they are skipped. OneDrive also marks its files
        /// and folders as reparse points, but those have no target and are real.
        /// </summary>
        private static bool IsLink(ref FileSystemEntry entry)
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                return false;
            }

            try
            {
                return entry.ToFileSystemInfo().LinkTarget is not null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return true;
            }
        }
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation information);

    [StructLayout(LayoutKind.Sequential)]
    private struct ByHandleFileInformation
    {
        public uint FileAttributes;
        public uint CreationTimeLow;
        public uint CreationTimeHigh;
        public uint LastAccessTimeLow;
        public uint LastAccessTimeHigh;
        public uint LastWriteTimeLow;
        public uint LastWriteTimeHigh;
        public uint VolumeSerialNumber;
        public uint FileSizeHigh;
        public uint FileSizeLow;
        public uint NumberOfLinks;
        public uint FileIndexHigh;
        public uint FileIndexLow;
    }
}
