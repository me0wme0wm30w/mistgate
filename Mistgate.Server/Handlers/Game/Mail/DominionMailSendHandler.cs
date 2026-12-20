using Mistgate.Game.Dominions;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Mail;

/// <summary>
/// CLIENT_GAME_DOMINION_MAIL_SEND {dominion_id, send_mail} -> GAME_CLIENT_DOMINION_MAIL_SEND {result, dominion_id,
/// last_dominion_mail_send_time} (+ GAME_CLIENT_COST_INFO with the paid balance): the master of the clan ruling the
/// dominion mails every member of that clan (<see cref="DominionMailService"/>). The cool time, cost and mail lifetime
/// are SYSTEM_DATA Mail_Send_King_* (Bicheon 2001) / Mail_Send_Emperor_* (Sabuk 1001): Delay, Cost_Type/Cost_Value,
/// Duration. Errors: MAIL_DOMINION_WRONG_TYPE, _NOT_EXISTS_GUILD, _NOT_OWN_GUILD, _FAIL_AUTH, _COOL_TIME, mail
/// validation errors, MAIL_SEND_COST_NOT_ENOUGH, MAIL_DOMINION_NOT_EXISTS_MEMBER.
/// </summary>
[Packet(PacketType.ClientGameDominionMailSend)]
public sealed class DominionMailSendHandler(DominionMailService dominionMail)
    : PacketHandler<CLIENT_GAME_DOMINION_MAIL_SEND>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_DOMINION_MAIL_SEND req)
    {
        var outcome = await dominionMail.SendAsync(ctx.Session.CharacterId, req.DominionId, req.SendMail);

        var reply = new GAME_CLIENT_DOMINION_MAIL_SEND
        {
            Result = outcome.Result,
            DominionId = req.DominionId,
            LastDominionMailSendTime = outcome.LastSendTime,
        };
        await ctx.SendAsync(PacketType.GameClientDominionMailSend, reply);

        if (outcome.Balance is { } paid)
        {
            var cost = new _packet_s_cost_info();
            cost.CostInfo.Add(paid);
            await ctx.SendAsync(PacketType.GameClientCostInfo, cost);
        }
    }
}
