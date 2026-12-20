using Mistgate.Domain.Characters;
using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Game.Mail;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_PRIZE -> WORLD_CLIENT_DOMINION_PRIZE. The owner master awards a prize (GUILD_DOMINION_PRIZE:
/// cost from the dominion tax, DominionPrizeLimit per grade) to a player, who receives DominionPrizeItemId by system
/// mail.
/// </summary>
[Packet(PacketType.ClientWorldDominionPrize)]
public sealed class DominionPrizeHandler(DominionService dominions, MailService mail)
    : PacketHandler<CLIENT_WORLD_DOMINION_PRIZE>
{
    private const int HistoryPrize = 2;

    /// <summary>"Prizes Received" mail preset, used when SYSTEM_DATA does not name one.</summary>
    private const int DefaultPrizeMailId = 12016;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_PRIZE req)
    {
        var response = new WORLD_CLIENT_DOMINION_PRIZE
        {
            DominionId = req.DominionId,
            PrizeTid = req.PrizeTid,
            TargetName = req.TargetName,
        };

        var prize = dominions.Guilds.Data.Table("GUILD_DOMINION_PRIZE").Find("DominionPrizeId", req.PrizeTid);
        var (dominion, guild, me, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            (int)req.DominionId,
            PacketError.DominionPrizeFailNotMatchGuild,
            PacketError.DominionPrizeFailNotAuthority);
        var target = await dominions.CharacterAsync((long)req.TargetUserUid, req.TargetName);

        if (error == PacketError.None)
        {
            error = await ValidateAndPayAsync(req, dominion, prize, target);
        }

        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }
        else
        {
            await AwardAsync(req, dominion, guild.Id, me.CharacterId, prize!, target!);
            response.TargetName = target!.Name;
        }

        response.DominionPrizeList.AddRange(await dominions.PrizeInfosAsync((int)req.DominionId));
        await ctx.SendAsync(PacketType.WorldClientDominionPrize, response);
    }

    /// <summary>Checks every rule in order; the tax is only spent once all the other checks pass.</summary>
    private async Task<PacketError> ValidateAndPayAsync(
        CLIENT_WORLD_DOMINION_PRIZE req,
        Domain.Dominions.Dominion dominion,
        CsvRow? prize,
        Character? target)
    {
        if (prize is null)
        {
            return PacketError.DominionPrizeFail;
        }

        if (target is null)
        {
            return PacketError.DominionPrizeFailNotExistUser;
        }

        var awarded = await dominions.AppointmentsAsync(dominion.Id, DominionAppointmentKind.Prize);
        var awardedOfThisPrize = awarded.Count(appointment => appointment.Tid == (int)req.PrizeTid);
        if (awardedOfThisPrize >= Math.Max(1, prize.Int("DominionPrizeLimit")))
        {
            return PacketError.DominionPrizeFailNotEnoughCount;
        }

        var cost = -prize.Long("DominionPrizeCostValue");
        if (await dominions.AddCurrencyAsync(dominion.Id, prize.Int("DominionPrizeCostType"), cost) is null)
        {
            return PacketError.DominionPrizeFailNotEnoughTax;
        }

        return PacketError.None;
    }

    private async Task AwardAsync(
        CLIENT_WORLD_DOMINION_PRIZE req,
        Domain.Dominions.Dominion dominion,
        long guildId,
        long myCharacterId,
        CsvRow prize,
        Character target)
    {
        var guilds = dominions.Guilds;

        dominions.Appoint(dominion.Id, DominionAppointmentKind.Prize, (int)req.PrizeTid, target.Id, target.Name);
        dominions.History(dominion.Id, guildId, HistoryPrize, history =>
        {
            history.PrizeTid = (int)req.PrizeTid;
            history.SenderId = myCharacterId;
            history.ReceiverId = target.Id;
            history.ReceiverName = target.Name;
        });
        await guilds.SaveAsync();

        // The prize item goes by mail because the receiver may be offline.
        var itemId = prize.Int("DominionPrizeItemId");
        if (itemId > 0)
        {
            var systemData = guilds.Data.Table("SYSTEM_DATA").Rows.FirstOrDefault();
            var mailId = systemData?.Int("Dominion_PRIZE_Reward_Mail") ?? DefaultPrizeMailId;
            await mail.SendPresetAsync(target.Id, mailId, [(itemId, 1)]);
        }

        var notify = new WORLD_CLIENT_DOMINION_PRIZE_NOTIFY
        {
            DominionTid = req.DominionId,
            PrizeTid = req.PrizeTid,
            TargetName = target.Name,
            SendUserUid = (ulong)myCharacterId,
        };
        await guilds.SendAsync(target.Id, PacketType.WorldClientDominionPrizeNotify, notify);
    }
}
