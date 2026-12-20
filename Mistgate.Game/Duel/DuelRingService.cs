using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Duel;

/// <summary>
/// The duel ring (<see cref="DuelRulesRegistry.RingRadius"/> around the flag), checked by the duel clock once the start
/// countdown is over: a duelist stepping out starts its ring-out countdown (GAME_CLIENT_DUEL_RINGOUT_TIME_START with the
/// moment it runs out, to both sides), stepping back in stops it (GAME_CLIENT_DUEL_RINGOUT_TIME_END), and a duelist still
/// out when it runs out loses the duel.
/// </summary>
public sealed class DuelRingService(DuelRulesRegistry rules, DuelService duels, WorldService world)
{
    /// <summary>Ring-out reason: the duelist left the ring.</summary>
    public const uint ReasonOutOfRing = 1;

    /// <summary>Ring-out end reason: the duelist came back into the ring.</summary>
    public const uint ReasonBackInRing = 0;

    public async Task CheckAsync(RunningDuel duel, DateTime now)
    {
        if (duel.Center is not { } center || !duel.Fighting(now))
        {
            return;
        }

        foreach (var side in duel.Sides)
        {
            if (world.Find(side) is not { } player)
            {
                continue;
            }

            if (PlanarMath.Dist(player.Position, center) <= rules.RingRadius)
            {
                await BackInRingAsync(duel, side);
            }
            else if (duel.OutSince(side) is not { } since)
            {
                await OutOfRingAsync(duel, side, now);
            }
            else if (now - since >= rules.RingOutTime)
            {
                await duels.FinishAsync(duel.OpponentOf(side), side);
                return;
            }
        }
    }

    private async Task OutOfRingAsync(RunningDuel duel, long characterId, DateTime now)
    {
        duel.MarkOut(characterId, now);

        var deadline = new DateTimeOffset(now + rules.RingOutTime, TimeSpan.Zero).ToUnixTimeMilliseconds();
        var notice = new GAME_CLIENT_DUEL_RINGOUT_TIME_START
        {
            UserUid = characterId,
            Reason = ReasonOutOfRing,
            DuelMsTime = deadline,
        };

        await TellBothAsync(duel, PacketType.GameClientDuelRingoutTimeStart, notice);
    }

    private async Task BackInRingAsync(RunningDuel duel, long characterId)
    {
        if (duel.OutSince(characterId) is null)
        {
            return;
        }

        duel.MarkBack(characterId);

        var notice = new GAME_CLIENT_DUEL_RINGOUT_TIME_END { UserUid = characterId, Reason = ReasonBackInRing };
        await TellBothAsync(duel, PacketType.GameClientDuelRingoutTimeEnd, notice);
    }

    private async Task TellBothAsync(RunningDuel duel, PacketType id, IMessage notice)
    {
        foreach (var side in duel.Sides)
        {
            await world.SendToAsync(side, id, notice);
        }
    }
}
