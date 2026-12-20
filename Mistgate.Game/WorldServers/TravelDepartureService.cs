using Mistgate.Domain.Characters;
using Mistgate.Game.Warp;
using Mistgate.Game.World;
using Mistgate.Persistence;

namespace Mistgate.Game.WorldServers;

/// <summary>
/// Leaving the home world for a temporary visit (expedition / Domination server): remember where the character stands at
/// home, put it on the arrival point, open the visit and hand the account a transit; the reconnecting client lands on the
/// target world.
/// </summary>
public sealed class TravelDepartureService(GameDbContext db, WorldRegistry worlds, WorldService world, WarpService warps)
{
    /// <summary>
    /// The arrival point: WARP_LOCATION <paramref name="warpLocationId"/>, else the start of
    /// <paramref name="stageId"/>.
    /// </summary>
    public WarpTarget? Arrival(int warpLocationId, int stageId)
    {
        return warps.Location(warpLocationId) ?? warps.StartOf(stageId);
    }

    /// <summary>
    /// Remember where the character stands at home, put it on the arrival point and hand the account a transit.
    /// </summary>
    public async Task DepartAsync(
        Character character,
        TransServerType kind,
        int targetWorldId,
        WarpTarget arrival,
        long endsAt,
        int lives,
        bool assassin)
    {
        var player = world.Find(character.Id);

        // A player in the world may have moved since the stored location was last saved.
        var visit = new WorldVisit
        {
            CharacterId = character.Id,
            AccountId = character.AccountId,
            HomeWorldId = character.WorldId,
            TargetWorldId = targetWorldId,
            Kind = kind,
            StartedAt = UnixTime.Now,
            EndsAt = endsAt,
            LifeCount = lives,
            AssassinMode = assassin,
            ReturnStageId = character.Location.StageId,
            ReturnX = player?.Position.X ?? character.Location.X,
            ReturnY = player?.Position.Y ?? character.Location.Y,
            ReturnZ = player?.Position.Z ?? character.Location.Z,
        };

        character.Location.StageId = arrival.StageId;
        character.Location.X = arrival.X;
        character.Location.Y = arrival.Y;
        character.Location.Z = arrival.Z;

        await db.SaveChangesAsync();

        await worlds.BeginVisitAsync(visit);
        await worlds.IssueTransitAsync(new WorldTransit(
            character.AccountId,
            character.Id,
            kind,
            targetWorldId,
            UnixTime.Now));

        if (player is not null)
        {
            await world.LeaveAsync(player, reason: 0);
        }
    }
}
