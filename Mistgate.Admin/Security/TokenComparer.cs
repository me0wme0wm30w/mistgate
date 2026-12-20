using System.Security.Cryptography;
using System.Text;

namespace Mistgate.Admin.Security;

/// <summary>Constant-time comparison of secret tokens.</summary>
public static class TokenComparer
{
    public static bool Same(string expected, string? candidate)
    {
        if (string.IsNullOrEmpty(candidate))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(candidate));
    }
}
