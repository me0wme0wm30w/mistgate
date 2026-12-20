namespace Mistgate.Updater.Infrastructure.Files;

/// <summary>Replaces a file in one rename: readers see the old content or the new, never a partial write.</summary>
public static class AtomicFile
{
    public static void WriteAllText(string path, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);

        var temp = path + ".tmp";
        File.WriteAllText(temp, content);
        File.Move(temp, path, overwrite: true);
    }
}
