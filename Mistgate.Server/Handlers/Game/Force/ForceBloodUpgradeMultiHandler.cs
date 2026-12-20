using Mistgate.Game.Force;
using Mistgate.Game.Stats;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Force;

/// <summary>
/// CLIENT_GAME_FORCE_BLOOD_UPGRADE_MULTI {request_data: force, slot, target level}
/// -> GAME_CLIENT_FORCE_BLOOD_UPGRADE_MULTI: repeat blood training until the target level is reached or materials run
/// out (max 100 tries).
/// </summary>
[Packet(PacketType.ClientGameForceBloodUpgradeMulti)]
public sealed class ForceBloodUpgradeMultiHandler(ForceService forces, CharacterStatsService stats)
    : PacketHandler<CLIENT_GAME_FORCE_BLOOD_UPGRADE_MULTI>
{
    private const int MaxTries = 100;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_FORCE_BLOOD_UPGRADE_MULTI req)
    {
        var reply = new GAME_CLIENT_FORCE_BLOOD_UPGRADE_MULTI();
        var target = req.RequestData ?? new _force_blood_info();

        if (ctx.Session.CharacterId is not { } characterId)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else
        {
            await TrainAsync(characterId, target, reply);
        }

        await ctx.SendAsync(PacketType.GameClientForceBloodUpgradeMulti, reply);

        if (ctx.Session.CharacterId is { } statsCharacterId)
        {
            await stats.PushAsync(ctx, statsCharacterId);
        }
    }

    private async Task TrainAsync(
        long characterId,
        _force_blood_info target,
        GAME_CLIENT_FORCE_BLOOD_UPGRADE_MULTI reply)
    {
        var deleted = new List<_stack_item_info>();
        var paid = new List<_cost_info>();
        ForceBloodOutcome? last = null;
        var leveled = false;

        for (var attempt = 0; attempt < MaxTries; attempt++)
        {
            last = await forces.UpgradeBloodAsync(characterId, target.ForceId, target.BloodSlotId, deleted, paid);
            if (last.Error == 0)
            {
                leveled = true;
            }
            else if (last.Error != (int)PacketError.ForceBloodUpgradeFailure)
            {
                break;
            }

            if (last.Blood is { } blood && blood.Level >= target.BloodSlotLevel)
            {
                break;
            }
        }

        reply.Result = leveled ? 0 : last?.Error ?? (int)PacketError.ForceBloodSmallCost;
        reply.Data = last?.Blood is { } finalBlood
            ? ForceService.View(finalBlood)
            : new _force_blood_info { ForceId = target.ForceId, BloodSlotId = target.BloodSlotId };
        reply.CostInfo.AddRange(paid.GroupBy(cost => cost.CostSubType).Select(group => group.Last()));
        reply.DelItemList.AddRange(deleted.GroupBy(item => item.Itemuid).Select(group => group.Last()));
    }
}
