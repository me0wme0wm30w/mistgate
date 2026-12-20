using Mistgate.Config;
using Mistgate.Game.Buffs;
using Mistgate.Game.Combat;
using Mistgate.Game.Objects;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Duel;

/// <summary>
/// Running duels from start to end. A duel plants its flag (SYSTEM_DATA.DuelFlagId) halfway between the duelists, the
/// centre of its ring; blows count after the start countdown, and the duel lasts <see cref="ServerConfig.DuelSeconds"/>
/// from then (GAME_CLIENT_DUEL_START carries its end time). It ends:
/// <list type="bullet">
/// <item>decided, GAME_CLIENT_DUEL_END {winner, loser}: one side brings the other down, gives up, stays out of the ring
/// too long (<see cref="DuelRingService"/>), or leaves its zone or the game (the side that left loses);</item>
/// <item>without a winner, GAME_CLIENT_DUEL_END with no winner and no loser: the time is up, or a side died to someone
/// other than its opponent.</item>
/// </list>
/// The flag goes, and both sides get the duel cooldown buff (no new duel until it ends) and their own PK mode again.
/// </summary>
public sealed class DuelService(
    DuelRegistry duels,
    DuelWatchRegistry watch,
    DuelRulesRegistry rules,
    WorldService world,
    PkStateService pkStates,
    BuffRegistry buffs,
    WorldObjectRegistry objects,
    ServerConfig config)
{
    public long? Opponent(long characterId) => duels.Opponent(characterId);

    public bool InDuel(PlayerEntity first, PlayerEntity second) => duels.Opponent(first.CharacterId) == second.CharacterId;

    /// <summary>The character dueled a moment ago: it can neither ask for nor accept a duel yet.</summary>
    public bool OnCooldown(long characterId)
    {
        var buffId = rules.CooldownBuffId;

        return buffId > 0 && buffs.Has(BuffRegistry.Player(characterId), buffId);
    }

    /// <summary>
    /// Start a duel between two players; returns the uid of its flag and its end (unix ms), or null when either side
    /// already duels.
    /// </summary>
    public async Task<(long FlagUid, long EndsAtMs)?> StartAsync(PlayerEntity first, PlayerEntity second)
    {
        var startsAt = DateTime.UtcNow + rules.StartDelay;
        var center = Midpoint(first.Position, second.Position);
        var duel = new RunningDuel
        {
            FirstId = first.CharacterId,
            SecondId = second.CharacterId,
            Center = rules.RingRadius > 0 ? center : null,
            StartsAt = startsAt,
            EndsAt = startsAt.AddSeconds(Math.Max(1, config.DuelSeconds)),
        };

        var endsAtMs = new DateTimeOffset(duel.EndsAt, TimeSpan.Zero).ToUnixTimeMilliseconds();
        if (rules.FlagObjectId > 0 && world.ZoneOf(first) is { } zone)
        {
            duel.Flag = await objects.PlantAsync(zone, rules.FlagObjectId, center, endsAtMs);
        }

        duel.FlagUid = duel.Flag is { } flag ? (long)flag.Uid : duels.NextFlagUid();
        if (!duels.Start(duel))
        {
            duel.Flag?.Retire();
            return null;
        }

        watch.Start();

        return (duel.FlagUid, endsAtMs);
    }

    /// <summary>A decided duel: <paramref name="winner"/> beat <paramref name="loser"/>. False when they were not dueling.</summary>
    public Task<bool> FinishAsync(PlayerEntity winner, PlayerEntity loser) =>
        FinishAsync(winner.CharacterId, loser.CharacterId, winner, loser);

    /// <summary>A decided duel between two characters found in the world.</summary>
    public Task<bool> FinishAsync(long winnerId, long loserId) =>
        FinishAsync(winnerId, loserId, world.Find(winnerId), world.Find(loserId));

    /// <summary>The duel of <paramref name="characterId"/> ends without a winner. False when it was not dueling.</summary>
    public async Task<bool> DrawAsync(long characterId)
    {
        if (duels.End(characterId) is not { } duel)
        {
            return false;
        }

        duel.Flag?.Retire();
        var end = new GAME_CLIENT_DUEL_END();

        foreach (var side in duel.Sides)
        {
            await CloseAsync(end, side, world.Find(side));
        }

        return true;
    }

    /// <summary>
    /// <paramref name="leaver"/> left its zone or the game while dueling and loses. It is already out of its zone: its
    /// own notice goes straight to its session, and the new zone gives it its PK mode. A duelist that changed zones
    /// gets the duel cooldown on its new entity; one that left the game does not (the cooldown buff ends at logout,
    /// BUFF.KeepType_LogOut 0).
    /// </summary>
    public async Task<bool> ForfeitAsync(PlayerEntity leaver)
    {
        if (duels.End(leaver.CharacterId) is not { } duel)
        {
            return false;
        }

        duel.Flag?.Retire();
        var winnerId = duel.OpponentOf(leaver.CharacterId);
        var end = new GAME_CLIENT_DUEL_END { WinnerUid = winnerId, LoserUid = leaver.CharacterId };

        await leaver.SendToAsync(PacketType.GameClientDuelEnd, end);
        await CloseAsync(end, winnerId, world.Find(winnerId));

        if (world.Find(leaver.CharacterId) is { } successor && !ReferenceEquals(successor, leaver))
        {
            await StartCooldownAsync(successor.CharacterId);
        }

        return true;
    }

    private async Task<bool> FinishAsync(long winnerId, long loserId, PlayerEntity? winner, PlayerEntity? loser)
    {
        if (duels.Opponent(loserId) != winnerId || duels.End(loserId) is not { } duel)
        {
            return false;
        }

        duel.Flag?.Retire();
        var end = new GAME_CLIENT_DUEL_END { WinnerUid = winnerId, LoserUid = loserId };

        await CloseAsync(end, winnerId, winner);
        await CloseAsync(end, loserId, loser);

        return true;
    }

    /// <summary>One side of an ended duel: the end notice, the duel cooldown and its own PK mode again.</summary>
    private async Task CloseAsync(GAME_CLIENT_DUEL_END end, long characterId, PlayerEntity? player)
    {
        if (player is null)
        {
            await world.SendToAsync(characterId, PacketType.GameClientDuelEnd, end);
            return;
        }

        await player.SendToAsync(PacketType.GameClientDuelEnd, end);
        await StartCooldownAsync(characterId);
        await pkStates.RefreshModeAsync(player);
    }

    /// <summary>The duel cooldown buff (SYSTEM_DATA.DuelCoolTimeBuff): no new duel until it ends.</summary>
    private async Task StartCooldownAsync(long characterId)
    {
        if (rules.CooldownBuffId is > 0 and var buffId)
        {
            await buffs.AttachAsync(BuffRegistry.Player(characterId), buffId, roll: false);
        }
    }

    private static _vector3 Midpoint(_vector3 first, _vector3 second) => new()
    {
        X = (first.X + second.X) / 2,
        Y = (first.Y + second.Y) / 2,
        Z = (first.Z + second.Z) / 2,
    };
}
