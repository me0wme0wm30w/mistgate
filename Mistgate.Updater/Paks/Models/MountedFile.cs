using CUE4Parse.FileProvider.Objects;

namespace Mistgate.Updater.Paks.Models;

/// <summary>A file found in an opened pak.</summary>
public sealed record MountedFile(MountedPak Pak, GameFile File)
{
    public byte[] Read() => Pak.Read(File);
}
