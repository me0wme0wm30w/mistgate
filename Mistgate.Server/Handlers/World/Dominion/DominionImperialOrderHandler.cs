using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_IMPERIAL_ORDER -> WORLD_CLIENT_DOMINION_IMPERIAL_ORDER. The owner master issues an imperial
/// order (GUILD_DOMINION_BUFF: cost from the dominion tax, DominionBuffCnt uses) on the dominion of that buff's type;
/// lasts one day.
/// </summary>
[Packet(PacketType.ClientWorldDominionImperialOrder)]
public sealed class DominionImperialOrderHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_IMPERIAL_ORDER>
{
    private const int HistoryImperialOrder = 4;
    private const int NoDominionType = -1;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_IMPERIAL_ORDER req)
    {
        var response = new WORLD_CLIENT_DOMINION_IMPERIAL_ORDER { DominionBuffId = req.DominionBuffId };
        var guilds = dominions.Guilds;

        var buff = guilds.Data.Table("GUILD_DOMINION_BUFF").Find("DominionBuffId", req.DominionBuffId);
        var mine = await guilds.MineAsync(ctx.Session.CharacterId);
        List<Domain.Dominions.Dominion> owned = mine is (var myGuild, _)
            ? await dominions.OwnedByAsync(myGuild.Id)
            : [];

        var buffDominionType = buff?.Int("DominionType") ?? NoDominionType;
        var dominion = owned.FirstOrDefault(candidate => dominions.Row(candidate.Id)?.Int("Type") == buffDominionType)
            ?? owned.FirstOrDefault();

        var error = await ValidateAndPayAsync(req, buff, mine, dominion);
        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
            await ctx.SendAsync(PacketType.WorldClientDominionImperialOrder, response);
            return;
        }

        var (guild, me) = mine!.Value;
        await IssueAsync(req, dominion!, guild, me.CharacterId);
        response.ImperialOrderCount = dominion!.ImperialOrderCount;

        await ctx.SendAsync(PacketType.WorldClientDominionImperialOrder, response);
    }

    /// <summary>Checks every rule in order; the tax is only spent once all the other checks pass.</summary>
    private async Task<PacketError> ValidateAndPayAsync(
        CLIENT_WORLD_DOMINION_IMPERIAL_ORDER req,
        CsvRow? buff,
        (Domain.Guilds.Guild Guild, Domain.Guilds.GuildMember Member)? mine,
        Domain.Dominions.Dominion? dominion)
    {
        if (buff is null)
        {
            return PacketError.DominionImperialOrderFail;
        }

        if (mine is not (_, var me))
        {
            return PacketError.DominionImperialOrderFailNotExistGuild;
        }

        if (dominion is null)
        {
            return PacketError.DominionImperialOrderFailNotMatchGuild;
        }

        if (me.Grade != GuildService.GradeMaster)
        {
            return PacketError.DominionImperialOrderFailNotAuthority;
        }

        if (dominion.ImperialOrder != 0 && dominion.ImperialOrderEndAt > DateTime.UtcNow)
        {
            return PacketError.DominionImperialOrderFailAlreadyExist;
        }

        var maxUses = Math.Max(1, buff.Int("DominionBuffCnt"));
        if (dominion.ImperialOrder == req.DominionBuffId && dominion.ImperialOrderCount >= maxUses)
        {
            return PacketError.DominionImperialOrderFailCountOrver;
        }

        var cost = -buff.Long("DominionBuffCostValue");
        if (await dominions.AddCurrencyAsync(dominion.Id, buff.Int("DominionBuffCostType"), cost) is null)
        {
            return PacketError.DominionImperialOrderFailNotEnoughTax;
        }

        return PacketError.None;
    }

    private async Task IssueAsync(
        CLIENT_WORLD_DOMINION_IMPERIAL_ORDER req,
        Domain.Dominions.Dominion dominion,
        Domain.Guilds.Guild guild,
        long myCharacterId)
    {
        var guilds = dominions.Guilds;

        var isRepeat = dominion.ImperialOrder == req.DominionBuffId;
        dominion.ImperialOrderCount = isRepeat ? dominion.ImperialOrderCount + 1 : 1;
        dominion.ImperialOrder = req.DominionBuffId;
        dominion.ImperialOrderEndAt = DateTime.UtcNow.AddDays(1);

        dominions.History(dominion.Id, guild.Id, HistoryImperialOrder, history =>
        {
            history.ImperialOrderTid = req.DominionBuffId;
            history.SenderId = myCharacterId;
            history.SenderName = guild.MasterName;
        });
        await guilds.SaveAsync();

        var notify = new WORLD_CLIENT_DOMINION_IMPERIAL_ORDER_NOTIFY
        {
            DominionId = dominion.Id,
            DominionBuffId = req.DominionBuffId,
            MasterUid = (ulong)guild.MasterId,
            MasterName = guild.MasterName,
        };
        await guilds.BroadcastAsync(guild.Id, PacketType.WorldClientDominionImperialOrderNotify, notify);
    }
}
