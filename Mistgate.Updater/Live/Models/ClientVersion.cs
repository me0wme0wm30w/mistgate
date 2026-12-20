using System.Globalization;
using Mistgate.Updater.Exceptions;

namespace Mistgate.Updater.Live.Models;

/// <summary>A client version "Major.Minor.Patch" (the keys of the bootstrap document), ordered numerically.</summary>
public readonly record struct ClientVersion(int Major, int Minor, int Patch) : IComparable<ClientVersion>
{
    public static bool TryParse(string? text, out ClientVersion version)
    {
        version = default;

        var parts = (text ?? "").Split('.');
        if (parts.Length != 3)
        {
            return false;
        }

        var numbers = new int[3];
        for (var i = 0; i < 3; i++)
        {
            if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]))
            {
                return false;
            }
        }

        version = new ClientVersion(numbers[0], numbers[1], numbers[2]);
        return true;
    }

    public static ClientVersion Parse(string text)
    {
        if (!TryParse(text, out var version))
        {
            throw new UpdateFailedException($"\"{text}\" is not a client version (Major.Minor.Patch)");
        }

        return version;
    }

    public int CompareTo(ClientVersion other)
    {
        if (Major != other.Major)
        {
            return Major.CompareTo(other.Major);
        }

        if (Minor != other.Minor)
        {
            return Minor.CompareTo(other.Minor);
        }

        return Patch.CompareTo(other.Patch);
    }

    public static bool operator <(ClientVersion a, ClientVersion b) => a.CompareTo(b) < 0;

    public static bool operator >(ClientVersion a, ClientVersion b) => a.CompareTo(b) > 0;

    public static bool operator <=(ClientVersion a, ClientVersion b) => a.CompareTo(b) <= 0;

    public static bool operator >=(ClientVersion a, ClientVersion b) => a.CompareTo(b) >= 0;

    public override string ToString() => $"{Major}.{Minor}.{Patch}";
}
