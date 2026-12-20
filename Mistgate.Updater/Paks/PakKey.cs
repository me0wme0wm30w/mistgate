using CUE4Parse.Encryption.Aes;
using Mistgate.Config;
using Mistgate.Updater.Exceptions;

namespace Mistgate.Updater.Paks;

/// <summary>The operator-supplied AES-256 key of the content paks.</summary>
public static class PakKey
{
    /// <summary>From <see cref="UpdaterSettings.PakAesKeyFile"/> or <see cref="UpdaterSettings.PakAesKey"/> (64 hex characters).</summary>
    public static FAesKey FromSettings(UpdaterSettings settings)
    {
        var hex = settings.PakAesKeyFile.Length > 0 ? File.ReadAllText(settings.PakAesKeyFile) : settings.PakAesKey;
        hex = hex.Trim();

        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            hex = hex[2..];
        }

        if (hex.Length != 64 || !hex.All(Uri.IsHexDigit))
        {
            throw new UpdateFailedException("no pak key: set Mistgate:Updater:PakAesKey or PakAesKeyFile (64 hex characters)");
        }

        return new FAesKey("0x" + hex);
    }
}
