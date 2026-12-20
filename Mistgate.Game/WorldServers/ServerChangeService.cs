using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Items;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Server transfer ("Wayfarer Travel"). Conditions and cost: <see cref="ServerChangeRulesService"/> (shared by every
/// world-travel feature). A transfer moves the character (WorldId, a free slot of the target world) and starts the
/// cooldown (CharacterProfile.LastServerChangeAt); the client then reconnects and lists the target world's characters.
/// </summary>
public sealed class ServerChangeService(
    GameDbContext db,
    GameTables data,
    WorldRegistry worlds,
    WorldService world,
    ProfileService profiles,
    ServerChangeRulesService rules,
    ILogger<ServerChangeService> log)
{
    /// <summary>Character slots per world when SYSTEM_DATA has none.</summary>
    private const int DefaultMaxCharactersPerWorld = 5;

    /// <summary>Character slots per world (SYSTEM_DATA.CharacterMaxSlotCount = 5).</summary>
    public int MaxCharactersPerWorld
    {
        get
        {
            var configured = data.Table("SYSTEM_DATA").Rows.FirstOrDefault()?.Int("CharacterMaxSlotCount") ?? 0;

            return configured > 0 ? configured : DefaultMaxCharactersPerWorld;
        }
    }

    /// <summary>Characters an account has on a world (not deleted).</summary>
    public Task<int> CharacterCountAsync(long accountId, int worldId)
    {
        return db.Characters.CountAsync(character =>
            character.AccountId == accountId
            && character.WorldId == worldId
            && character.DeletedAt == null);
    }

    /// <summary>
    /// GAME_CLIENT_SERVER_CHANGE_WORLD_LIST: every world with the account's character count and whether it accepts
    /// transfers.
    /// </summary>
    public async Task<GAME_CLIENT_SERVER_CHANGE_WORLD_LIST> WorldListAsync(Character character)
    {
        var countsByWorld = await db.Characters
            .Where(owned => owned.AccountId == character.AccountId && owned.DeletedAt == null)
            .GroupBy(owned => owned.WorldId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(entry => entry.Key, entry => entry.Count);

        var reply = new GAME_CLIENT_SERVER_CHANGE_WORLD_LIST
        {
            CurrentWorldId = (uint)character.WorldId,
            IsServerExpedition = worlds.VisitOf(character.Id) is not null,
            SiegeUseTime = 0,
        };

        var maxCharacters = MaxCharactersPerWorld;

        foreach (var worldServer in worlds.All)
        {
            var characterCount = countsByWorld.GetValueOrDefault(worldServer.Id);
            var acceptsTransfer = worldServer.Id != character.WorldId
                && worldServer.Open
                && worldServer.TransferTarget
                && characterCount < maxCharacters;

            reply.WorldList.Add(new _ServerChangeInfo
            {
                WorldId = (uint)worldServer.Id,
                WorldName = worldServer.Name,
                CharacterCount = characterCount,
                ServerChange = acceptsTransfer,
                Regionid = (uint)worlds.RegionIdOf(worldServer),
                Region = (uint)worlds.RegionIdOf(worldServer),
            });
        }

        return reply;
    }

    /// <summary>
    /// CLIENT_GAME_SERVER_CHANGE_START: verify target, conditions and cost, then move the character to the target
    /// world. Returns (PacketError, consumed changes). On success the account gets a transit to the target world so the
    /// reconnecting client lands in that world's lobby.
    /// </summary>
    public async Task<(int Result, ItemChanges Changes)> TransferAsync(PacketContext ctx, int targetWorldId)
    {
        var changes = new ItemChanges();

        var character = await CurrentCharacterAsync(ctx);
        if (character is null)
        {
            return ((int)PacketError.ServerChangeDataNullptr, changes);
        }

        var targetError = await CheckTargetAsync(character, targetWorldId);
        if (targetError != 0)
        {
            return (targetError, changes);
        }

        var error = await rules.CheckAsync(character, ServerChangeFlow.Transfer);
        if (error != 0)
        {
            return (error, changes);
        }

        error = await rules.ChargeAsync(character, ServerChangeFlow.Transfer, changes);
        if (error != 0)
        {
            return (error, changes);
        }

        var fromWorldId = character.WorldId;

        character.WorldId = targetWorldId;
        character.Slot = await NextSlotAsync(character, targetWorldId);

        var profile = await profiles.GetAsync(character.Id);
        profile.LastServerChangeAt = UnixTime.Now;

        await db.SaveChangesAsync();

        var player = world.Find(character.Id);
        if (player is not null)
        {
            await world.LeaveAsync(player, reason: 0);
        }

        var transit = new WorldTransit(
            character.AccountId,
            character.Id,
            TransServerType.None,
            targetWorldId,
            UnixTime.Now);
        await worlds.IssueTransitAsync(transit);
        ctx.Session.WorldId = targetWorldId;

        log.LogInformation(
            "server change: {Name} ({Id}) moved world {From} -> {To}",
            character.Name,
            character.Id,
            fromWorldId,
            targetWorldId);

        return (0, changes);
    }

    private async Task<Character?> CurrentCharacterAsync(PacketContext ctx)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return null;
        }

        return await db.Characters.FirstOrDefaultAsync(character =>
            character.Id == characterId && character.DeletedAt == null);
    }

    private async Task<int> CheckTargetAsync(Character character, int targetWorldId)
    {
        if (worlds.VisitOf(character.Id) is not null)
        {
            return (int)PacketError.ServerChangeAlreadyStartExpedition;
        }

        var target = worlds.Find(targetWorldId);
        if (target is null || targetWorldId == character.WorldId || !target.Open || !target.TransferTarget)
        {
            return (int)PacketError.ServerChangeCannotChangeWorld;
        }

        if (await CharacterCountAsync(character.AccountId, targetWorldId) >= MaxCharactersPerWorld)
        {
            return (int)PacketError.ServerChangeTargetServerCharacterCountFull;
        }

        return 0;
    }

    /// <summary>The slot after the account's highest slot on the target world, 0 when it has none there.</summary>
    private async Task<int> NextSlotAsync(Character character, int targetWorldId)
    {
        var highestSlot = await db.Characters
            .Where(other => other.AccountId == character.AccountId
                && other.WorldId == targetWorldId
                && other.Id != character.Id)
            .Select(other => (int?)other.Slot)
            .MaxAsync();

        return highestSlot is { } slot ? slot + 1 : 0;
    }
}
