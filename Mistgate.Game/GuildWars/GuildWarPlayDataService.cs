using Mistgate.Game.Achievements;
using Mistgate.Game.Guilds;
using Mistgate.Game.GuildWars.Sabuk;

namespace Mistgate.Game.GuildWars;

/// <summary>
/// A settled guild war on the play-data counters: every castle siege fighter counts the siege (a win for the winning
/// guild's fighters, its ranking score reached), every strong point fighter counts the valley conquest (and its win);
/// the winning guild's master counts the castle siege win as its leader, and the Sabuk castle round winner's master
/// counts the Sabuk clash win.
/// </summary>
public sealed class GuildWarPlayDataService(GuildService guilds, PlayDataService playData)
{
    public async Task CountAsync(GuildWarBattle battle, long winner)
    {
        var batches = battle.Users.Values
            .SelectMany(fighter => FighterBatches(battle.Kind, fighter, winner > 0 && fighter.GuildId == winner))
            .ToList();

        var winnerMaster = winner > 0 ? (await guilds.FindAsync(winner))?.MasterId ?? 0 : 0;
        if (winnerMaster > 0 && battle.Kind == GuildWarKind.Siege)
        {
            batches.Add(playData.Batch(winnerMaster, PlayDataEvents.SiegeWonAsLeader()));
        }

        if (winnerMaster > 0 && battle.Kind == GuildWarKind.Sabuk && battle.Round == SabukObjectives.CastleRound)
        {
            batches.Add(playData.Batch(winnerMaster, PlayDataEvents.SabukClashWonAsLeader()));
        }

        await playData.RecordManyAsync(batches);
    }

    private IEnumerable<PlayDataBatch> FighterBatches(GuildWarKind kind, GuildWarUserScore fighter, bool won)
    {
        if (kind == GuildWarKind.Siege)
        {
            yield return playData.Batch(fighter.CharacterId, PlayDataEvents.SiegeFought(won));
            yield return playData.Batch(fighter.CharacterId, PlayDataEvents.SiegeScoreReached(), fighter.Total);
        }

        if (kind == GuildWarKind.StrongPoint)
        {
            yield return playData.Batch(fighter.CharacterId, PlayDataEvents.ValleyConquestFought(won));
        }
    }
}
