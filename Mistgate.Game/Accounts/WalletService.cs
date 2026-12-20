using System.Security.Cryptography;
using Mistgate.Domain.Content;
using Mistgate.Game.Characters;
using Mistgate.Protocol;

namespace Mistgate.Game.Accounts;

/// <summary>
/// Blockchain / wallet side of the client (WEMIX, DRACO, HYDRA, NFT characters). This server runs no chain: wallet
/// addresses the client registers are remembered, nonces and transaction ids are generated locally, balances are 0 and
/// token exchanges are refused with COMMON_CAN_NOT_USE_CONTENTS.
/// </summary>
public sealed class WalletService(ContentProgressService progress)
{
    /// <summary>Placeholder contract address returned for every contract.</summary>
    public const string NullAddress = "0x0000000000000000000000000000000000000000";

    /// <summary>Result code for disabled chain operations.</summary>
    public const int Disabled = (int)PacketError.CommonCanNotUseContents;

    /// <summary>"0x" followed by 40 hex digits.</summary>
    private const int AddressLength = 42;

    private const int TxHashBytes = 32;

    /// <summary>Owner key: the character id in game, or -account id in the lobby.</summary>
    public static long Owner(long? characterId, long? accountId) => characterId ?? -(accountId ?? 0);

    public async Task<string> AddressAsync(long owner)
    {
        var wallet = await progress.FindAsync(owner, ContentKinds.Wallet, 0);

        return wallet?.Data ?? "";
    }

    /// <summary>Remember a wallet address; returns 0 or COMMON_WRONG_WEMIX_ADDRESS for malformed addresses.</summary>
    public async Task<int> RegisterAsync(long owner, string address)
    {
        if (!IsAddress(address))
        {
            return (int)PacketError.CommonWrongWemixAddress;
        }

        var wallet = await progress.GetAsync(owner, ContentKinds.Wallet, 0);
        wallet.Data = address;
        wallet.Time = UnixTime.Now;
        ContentProgressService.Touch(wallet);

        await progress.SaveAsync();

        return 0;
    }

    public static bool IsAddress(string address)
    {
        return address.Length == AddressLength
            && address.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            && address[2..].All(Uri.IsHexDigit);
    }

    public static string Nonce() => RandomNumberGenerator.GetInt32(1, int.MaxValue).ToString();

    /// <summary>Fake transaction hash (0x + 64 hex).</summary>
    public static string TxHash()
    {
        var hash = Convert.ToHexString(RandomNumberGenerator.GetBytes(TxHashBytes)).ToLowerInvariant();

        return "0x" + hash;
    }
}
