using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;

namespace Mistgate.Game.Auth;

/// <summary>
/// Files only the account running the server may read or write: mode 0600 on Unix; on Windows an access list that
/// grants the current user full control and inherits nothing from the folder.
/// </summary>
public static class OwnerOnlyFile
{
    private const UnixFileMode OwnerReadWrite = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    private const int MoveAttempts = 50;

    private static readonly TimeSpan MoveRetryDelay = TimeSpan.FromMilliseconds(10);

    /// <summary>Create (or replace) the file with <paramref name="text"/>, owner-only from the moment it exists.</summary>
    public static void Write(string path, string text) => Write(path, Encoding.UTF8.GetBytes(text));

    /// <summary>
    /// Create (or replace) the file with <paramref name="bytes"/>, owner-only from the moment it exists. The content is
    /// written to a new owner-only file next to it and moved into place, so the file is never missing or half written.
    /// </summary>
    public static void Write(string path, byte[] bytes)
    {
        var staged = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            CreateNew(staged, bytes);
            MoveIntoPlace(staged, path);
        }
        finally
        {
            RemoveStaged(staged);
        }
    }

    /// <summary>Best effort: a staged copy that cannot be removed must not hide why the write failed.</summary>
    private static void RemoveStaged(string staged)
    {
        try
        {
            File.Delete(staged);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Left behind next to the target; the next write uses a new name.
        }
    }

    /// <summary>
    /// Replace the file; a reader holding it open for a moment is waited for briefly. A missing file or folder is not
    /// waited for.
    /// </summary>
    private static void MoveIntoPlace(string staged, string path)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(staged, path, overwrite: true);
                return;
            }
            catch (Exception exception) when (Transient(exception) && attempt < MoveAttempts)
            {
                Thread.Sleep(MoveRetryDelay);
            }
        }
    }

    private static bool Transient(Exception exception) =>
        exception is UnauthorizedAccessException
            or IOException and not (FileNotFoundException or DirectoryNotFoundException);

    private static void CreateNew(string path, byte[] bytes)
    {
        if (OperatingSystem.IsWindows())
        {
            var file = new FileInfo(path);
            using var created = file.Create(
                FileMode.CreateNew,
                FileSystemRights.FullControl,
                FileShare.None,
                bufferSize: 4096,
                FileOptions.None,
                OwnerOnlySecurity());
            created.Write(bytes);
            return;
        }

        var options = new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.Write,
            UnixCreateMode = OwnerReadWrite,
        };

        using var stream = new FileStream(path, options);
        stream.Write(bytes);
    }

    /// <summary>
    /// Make an existing file owner-only, best effort: false when the file system refused (the file keeps working, only
    /// less protected).
    /// </summary>
    public static bool TryRestrict(string path)
    {
        try
        {
            Restrict(path);
            return true;
        }
        catch (SystemException)
        {
            return false;
        }
    }

    /// <summary>Make an existing file owner-only.</summary>
    public static void Restrict(string path)
    {
        if (OperatingSystem.IsWindows())
        {
            new FileInfo(path).SetAccessControl(OwnerOnlySecurity());
            return;
        }

        File.SetUnixFileMode(path, OwnerReadWrite);
    }

    [SupportedOSPlatform("windows")]
    private static FileSecurity OwnerOnlySecurity()
    {
        var owner = WindowsIdentity.GetCurrent().User!;
        var security = new FileSecurity();

        security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        security.AddAccessRule(new FileSystemAccessRule(owner, FileSystemRights.FullControl, AccessControlType.Allow));

        return security;
    }
}
