using System.IO.Hashing;
using Mistgate.Updater.Patches.Models;

namespace Mistgate.Updater.Patches;

/// <summary>
/// Checks a local pak against its manifest entry: same size, and the same zlib CRC-32 of its last 1024 bytes (the checksum
/// the content manifest lists).
/// </summary>
public static class PatchFileVerifier
{
    public const int TailLength = 1024;

    public static bool Matches(string path, PatchFile pak)
    {
        if (!File.Exists(path) || new FileInfo(path).Length != pak.Size)
        {
            return false;
        }

        return TailCrc(path) == pak.Crc;
    }

    /// <summary>CRC-32 of the last <see cref="TailLength"/> bytes (the whole file when it is shorter).</summary>
    public static uint TailCrc(string path)
    {
        using var file = File.OpenRead(path);

        var tail = new byte[Math.Min(TailLength, file.Length)];
        file.Seek(-tail.Length, SeekOrigin.End);
        file.ReadExactly(tail);

        return Crc32.HashToUInt32(tail);
    }
}
