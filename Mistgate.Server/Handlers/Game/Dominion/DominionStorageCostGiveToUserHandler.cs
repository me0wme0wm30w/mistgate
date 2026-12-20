using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Dominion;

/// <summary>
/// CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_USER (60631) -> GAME_CLIENT_DOMINION_STORAGE_COST_GIVE_TO_USER. Owner
/// master pays dominion storage to players.
/// </summary>
[Packet(PacketType.ClientGameDominionStorageCostGiveToUser)]
public sealed class DominionStorageCostGiveToUserHandler(DominionService dominions, InventoryService inventory)
    : PacketHandler<CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_USER>
{
    private const int HistoryGiveToUser = 11;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_USER req)
    {
        var reply = new GAME_CLIENT_DOMINION_STORAGE_COST_GIVE_TO_USER { DominionTid = req.DominionTid };
        var cost = req.CostInfo ?? new _cost_info();

        var (dominion, guild, member, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.MailDominionNotOwnGuild,
            PacketError.GuildNotMaster);

        if (error != PacketError.None)
        {
            reply.Result = GuildService.ErrorCode(error);
        }
        else if (cost.CurrentValue <= 0)
        {
            reply.Result = GuildService.ErrorCode(PacketError.DominionStorageNotEnoughCost);
        }
        else
        {
            await GiveToUsersAsync(req, reply, cost, dominion.Id, guild.Id, guild.MasterName, member.CharacterId);

            if (reply.TargetUserList.Count == 0)
            {
                reply.Result = GuildService.ErrorCode(PacketError.DominionStorageNotEnoughCost);
            }

            await dominions.Guilds.SaveAsync();
        }

        var remaining = await dominions.CurrencyAsync(req.DominionTid, cost.CostSubType);
        reply.RemainCostInfo = new _cost_info { CostSubType = cost.CostSubType, CurrentValue = remaining.Amount };

        await ctx.SendAsync(PacketType.GameClientDominionStorageCostGiveToUser, reply);
    }

    private async Task GiveToUsersAsync(
        CLIENT_GAME_DOMINION_STORAGE_COST_GIVE_TO_USER req,
        GAME_CLIENT_DOMINION_STORAGE_COST_GIVE_TO_USER reply,
        _cost_info cost,
        int dominionId,
        long guildId,
        string masterName,
        long senderId)
    {
        foreach (var targetUid in req.TargetUserUidList.Distinct())
        {
            var character = await dominions.Guilds.CharacterAsync((long)targetUid);
            var entry = new _dominion_cost_give_target_user_name
            {
                UserUid = targetUid,
                CharacterName = character?.Name ?? "",
            };

            if (character is null
                || await dominions.AddCurrencyAsync(dominionId, cost.CostSubType, -cost.CurrentValue) is null)
            {
                reply.TargetUserFailList.Add(entry);
                continue;
            }

            entry.CanRecvLimit = await inventory.AddCurrencyAsync(character.Id, cost.CostSubType, cost.CurrentValue);

            dominions.History(dominionId, guildId, HistoryGiveToUser, history =>
            {
                history.IsStorage = true;
                history.SenderId = senderId;
                history.SenderName = masterName;
                history.ReceiverId = character.Id;
                history.ReceiverName = character.Name;
                history.CostType = cost.CostSubType;
                history.CostValue = cost.CurrentValue;
            });

            reply.TargetUserList.Add(entry);
        }
    }
}
