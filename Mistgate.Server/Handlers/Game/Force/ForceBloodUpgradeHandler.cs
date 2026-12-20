using Mistgate.Game.Force;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Force;

/// <summary>CLIENT_GAME_FORCE_BLOOD_UPGRADE -> GAME_CLIENT_FORCE_BLOOD_UPGRADE: one blood slot training step.</summary>
[Packet(PacketType.ClientGameForceBloodUpgrade)]
public sealed class ForceBloodUpgradeHandler(ForceService forces, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_FORCE_BLOOD_UPGRADE>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_FORCE_BLOOD_UPGRADE req)
    {
        var reply = new GAME_CLIENT_FORCE_BLOOD_UPGRADE();
        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            var outcome = await forces.UpgradeBloodAsync(characterId, req.ForceId, req.BloodSlotId);

            reply.Result = outcome.Error;
            reply.Data = outcome.Blood is { } blood
                ? ForceService.View(blood)
                : new _force_blood_info { ForceId = req.ForceId, BloodSlotId = req.BloodSlotId };
            reply.CostInfo = outcome.Costs.FirstOrDefault();
            reply.DelItemList.AddRange(outcome.Deleted);
        }

        await ctx.SendAsync(PacketType.GameClientForceBloodUpgrade, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }
}
