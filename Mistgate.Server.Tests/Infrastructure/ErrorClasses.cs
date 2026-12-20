using Mistgate.Protocol;
using Xunit;

namespace Mistgate.Server.Tests.Infrastructure;

/// <summary>
/// The class the game's error table (STRING_ERROR.ErrorType) gives each result code. Class 99 is critical: the player's
/// game ends when a reply carries such a code (docs/result-codes.md). Refusals of everyday requests must use another
/// class.
/// </summary>
public static class ErrorClasses
{
    public const int Critical = 99;

    private static readonly Lazy<IReadOnlyDictionary<int, int>> Types = new(() => TestServer.Data.Table("STRING_ERROR").Rows
        .ToDictionary(row => row.Int("ErrorId"), row => row.Int("ErrorType")));

    /// <summary>The ErrorType of <paramref name="code"/>, or null when the table has no row for it.</summary>
    public static int? TypeOf(int code) => Types.Value.TryGetValue(code, out var type) ? type : null;

    public static bool IsCritical(int code) => TypeOf(code) == Critical;

    /// <summary>Asserts that <paramref name="code"/> is a refusal the player sees as a notice: it has a row, not critical.</summary>
    public static void AssertNotice(int code)
    {
        Assert.NotEqual(0, code);
        var type = TypeOf(code);
        Assert.True(type is not null, $"result {code} ({(PacketError)code}) has no row in the error table");
        Assert.True(type != Critical, $"result {code} ({(PacketError)code}) is critical: the player's game would end");
    }
}
