using Mistgate.Game.CompetitiveRaids;
using Mistgate.Game.Instances;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Zone;

/// <summary>
/// CLIENT_GAME_COMPETE_DUNGEON_OUT_WAIT ("Leave Raid") -> GAME_CLIENT_COMPETE_DUNGEON_OUT_WAIT, then the raider leaves the
/// Competitive Raid's instance for its previous location (<see cref="InstanceExitService.LeaveAsync"/>). Only a player
/// of a Competitive Raid may ask (COMPETE_DUNGEON_ERROR_NOT_COMPETE_DUNGEON_MAP otherwise); leaving before the result
/// gives up the raid's rewards.
/// </summary>
[Packet(PacketType.ClientGameCompeteDungeonOutWait)]
public sealed class CompeteDungeonOutWaitHandler(CompeteRaidRegistry raids, InstanceExitService exits)
    : PacketHandler<CLIENT_GAME_COMPETE_DUNGEON_OUT_WAIT>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_COMPETE_DUNGEON_OUT_WAIT req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            var noCharacter = new GAME_CLIENT_COMPETE_DUNGEON_OUT_WAIT { Result = (int)PacketError.CommonNotExistsCharacter };
            await ctx.SendAsync(PacketType.GameClientCompeteDungeonOutWait, noCharacter);
            return;
        }

        if (raids.Of(characterId) is null)
        {
            var refused = new GAME_CLIENT_COMPETE_DUNGEON_OUT_WAIT
            {
                Result = (int)PacketError.CompeteDungeonErrorNotCompeteDungeonMap,
            };
            await ctx.SendAsync(PacketType.GameClientCompeteDungeonOutWait, refused);
            return;
        }

        await ctx.SendAsync(PacketType.GameClientCompeteDungeonOutWait, new GAME_CLIENT_COMPETE_DUNGEON_OUT_WAIT());
        await exits.LeaveAsync(ctx);
    }
}
