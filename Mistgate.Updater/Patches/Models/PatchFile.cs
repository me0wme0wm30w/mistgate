namespace Mistgate.Updater.Patches.Models;

/// <summary>
/// One content pak of the content manifest. <see cref="Crc"/> is the zlib CRC-32 of the pak's last 1024 bytes (<see cref="PatchFileVerifier.TailCrc"/>).
/// The manifest writes the numbers as strings.
/// </summary>
public sealed record PatchFile(string FileName, long Size, uint Crc, string? Version);
