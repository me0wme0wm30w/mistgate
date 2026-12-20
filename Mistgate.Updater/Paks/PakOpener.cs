using System.Buffers.Binary;
using CUE4Parse.Encryption.Aes;
using CUE4Parse.UE4.Pak;
using CUE4Parse.UE4.Versions;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;
using Mistgate.Updater.Infrastructure.Http;
using Mistgate.Updater.Patches;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Paks;

/// <summary>
/// Opens paks with CUE4Parse (UE 4.27): a local file, or a manifest pak from <see cref="UpdaterSettings.LocalPaksDir"/> when its size
/// and tail CRC match the manifest and from the CDN (ranged reads) otherwise.
/// </summary>
public sealed class PakOpener(LiveHttpClient http, UpdaterSettings settings)
{
    /// <summary>First four bytes of every cooked UE package.</summary>
    private const uint PackageTag = 0x9E2A83C1;

    private static readonly VersionContainer Versions = new(EGame.GAME_UE4_27);

    public static MountedPak OpenLocal(string path, FAesKey key)
    {
        return Mount(() => new PakFileReader(new FileInfo(path), Versions), Path.GetFileName(path), key);
    }

    public MountedPak OpenManifestPak(PatchLocation location, PatchFile pak, FAesKey key, CancellationToken ct)
    {
        if (settings.LocalPaksDir.Length > 0)
        {
            var local = Path.Combine(settings.LocalPaksDir, pak.FileName);
            if (PatchFileVerifier.Matches(local, pak))
            {
                return Mount(() => new PakFileReader(new FileInfo(local), Versions), pak.FileName, key);
            }
        }

        var stream = new HttpRangeStream(http, location.PakUrl(pak.FileName), pak.Size, ct);

        return Mount(() => new PakFileReader(pak.FileName, stream, Versions), pak.FileName, key);
    }

    private static MountedPak Mount(Func<PakFileReader> create, string name, FAesKey key)
    {
        PakFileReader? reader = null;

        try
        {
            reader = create();
            reader.AesKey = key;
            reader.Mount(StringComparer.OrdinalIgnoreCase);

            var pak = new MountedPak(reader);
            RequireRightKey(pak);

            return pak;
        }
        catch (Exception e) when (e is not (OperationCanceledException or UpdateFailedException))
        {
            reader?.Dispose();
            throw new UpdateFailedException($"{name}: unreadable pak ({e.Message}); is the pak key right?", e);
        }
    }

    /// <summary>
    /// A wrong key does not fail the decryption itself, it yields garbage: so the smallest cooked package of the pak is read and must
    /// start with the UE package tag. Paks without packages (the table pak) are verified by their content instead.
    /// </summary>
    private static void RequireRightKey(MountedPak pak)
    {
        var probe = pak.Files.Where(file => file.IsUePackage).MinBy(file => file.Size);
        if (probe is null)
        {
            return;
        }

        var bytes = pak.Read(probe);
        if (bytes.Length < 4 || BinaryPrimitives.ReadUInt32LittleEndian(bytes) != PackageTag)
        {
            throw new UpdateFailedException($"{pak.Name}: content does not decrypt (wrong pak key?)");
        }
    }
}
