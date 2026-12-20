using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Guild;

/// <summary>
/// CLIENT_GAME_GUILD_COST_GIVE_TO_USER_LIST (60638) -> GAME_CLIENT_GUILD_COST_GIVE_TO_USER_LIST. Members that can
/// receive guild funds.
/// </summary>
[Packet(PacketType.ClientGameGuildCostGiveToUserList)]
public sealed class GuildCostGiveToUserListHandler(GuildService guilds)
    : PacketHandler<CLIENT_GAME_GUILD_COST_GIVE_TO_USER_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_GUILD_COST_GIVE_TO_USER_LIST req)
    {
        var reply = new GAME_CLIENT_GUILD_COST_GIVE_TO_USER_LIST { CostType = req.CostType, PopupType = req.PopupType };
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, _))
        {
            reply.Result = GuildService.ErrorCode(PacketError.GuildNotMember);
        }
        else
        {
            var currency = await guilds.CurrencyAsync(guild.Id, req.CostType);
            var balance = (int)Math.Min(int.MaxValue, currency.Amount);

            var members = await guilds.MembersAsync(guild.Id);
            reply.ListInfo.AddRange(members.Select(member => new can_recieve_cost_list_info
            {
                UserUid = (ulong)member.CharacterId,
                CanRecieveCostValue = balance,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientGuildCostGiveToUserList, reply);
    }
}
