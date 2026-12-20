using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Principal;
using Xunit;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>Checks that a file is readable and writable by the current account only.</summary>
public static class OwnerOnlyAssert
{
    public static void Holds(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
            return;
        }

        HoldsOnWindows(path);
    }

    [SupportedOSPlatform("windows")]
    private static void HoldsOnWindows(string path)
    {
        var owner = WindowsIdentity.GetCurrent().User;
        var security = new FileInfo(path).GetAccessControl();
        var rules = security.GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToList();

        Assert.True(security.AreAccessRulesProtected);
        Assert.NotEmpty(rules);
        Assert.All(rules, rule => Assert.Equal(owner, rule.IdentityReference));
    }
}
