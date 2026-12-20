using Mistgate.Domain.Characters;
using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_GIVE_TITLE -> WORLD_CLIENT_DOMINION_GIVE_TITLE. The owner master grants / revokes a dominion
/// title to any player.
/// </summary>
[Packet(PacketType.ClientWorldDominionGiveTitle)]
public sealed class DominionGiveTitleHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_GIVE_TITLE>
{
    private const int HistoryTitle = 3;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_GIVE_TITLE req)
    {
        var response = new WORLD_CLIENT_DOMINION_GIVE_TITLE
        {
            DominionTid = req.DominionTid,
            TitleTid = req.TitleTid,
            TargetUserUid = req.TargetUserUid,
            TargetUserName = req.TargetUserName,
            IsGive = req.IsGive,
        };

        var (dominion, guild, me, error) = await dominions.AsOwnerMasterAsync(
            ctx.Session.CharacterId,
            req.DominionTid,
            PacketError.DominionTitleChagneFailNotMatchGuild,
            PacketError.DominionTitleChagneFailNotAuthority);
        var target = await dominions.CharacterAsync((long)req.TargetUserUid, req.TargetUserName);
        List<DominionAppointment> titles = error == PacketError.None
            ? await dominions.AppointmentsAsync(dominion.Id, DominionAppointmentKind.Title)
            : [];

        if (error == PacketError.None)
        {
            error = Validate(req, target, me.CharacterId, titles);
        }

        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
        }
        else
        {
            await ApplyAsync(req, dominion, guild, me.CharacterId, target!, titles, response);
        }

        await ctx.SendAsync(PacketType.WorldClientDominionGiveTitle, response);
    }

    private static PacketError Validate(
        CLIENT_WORLD_DOMINION_GIVE_TITLE req,
        Character? target,
        long myCharacterId,
        List<DominionAppointment> titles)
    {
        if (target is null)
        {
            return PacketError.DominionTitleChagneFailNotExistUser;
        }

        if (target.Id == myCharacterId)
        {
            return PacketError.DominionTitleChagneFailMyself;
        }

        if (req.IsGive && titles.Any(title => title.Tid == req.TitleTid && title.TargetId == target.Id))
        {
            return PacketError.DominionTitleChagneFailSameTitle;
        }

        return PacketError.None;
    }

    private async Task ApplyAsync(
        CLIENT_WORLD_DOMINION_GIVE_TITLE req,
        Domain.Dominions.Dominion dominion,
        Domain.Guilds.Guild guild,
        long myCharacterId,
        Character target,
        List<DominionAppointment> titles,
        WORLD_CLIENT_DOMINION_GIVE_TITLE response)
    {
        // Granting moves the title to the new holder; revoking removes only the target's copy.
        var removed = titles.Where(title => title.Tid == req.TitleTid && (req.IsGive || title.TargetId == target.Id));
        foreach (var title in removed)
        {
            dominions.Remove(title);
        }

        if (req.IsGive)
        {
            dominions.Appoint(dominion.Id, DominionAppointmentKind.Title, req.TitleTid, target.Id, target.Name);
        }

        dominions.History(dominion.Id, guild.Id, HistoryTitle, history =>
        {
            history.TitleTid = req.TitleTid;
            history.SenderId = myCharacterId;
            history.ReceiverId = target.Id;
            history.ReceiverName = target.Name;
        });
        await dominions.Guilds.SaveAsync();

        response.TargetUserUid = (ulong)target.Id;
        response.TargetUserName = target.Name;

        var targetNotify = new WORLD_CLIENT_DOMINION_GIVE_TITLE_TARGET_NOTIFY
        {
            DominionTid = dominion.Id,
            TargetUserUid = (ulong)target.Id,
            TitleTid = req.TitleTid,
            IsGive = req.IsGive,
            GuildUid = (ulong)guild.Id,
        };
        await dominions.NotifyAsync(target.Id, PacketType.WorldClientDominionGiveTitleTargetNotify, targetNotify);

        if (req.IsGive)
        {
            var guildNotify = new WORLD_CLIENT_DOMINION_GIVE_TITLE_NOTIFY
            {
                TitleTid = req.TitleTid,
                TargetUserUid = (ulong)target.Id,
                TargetUserName = target.Name,
            };
            await dominions.Guilds.BroadcastAsync(guild.Id, PacketType.WorldClientDominionGiveTitleNotify, guildNotify);
        }
    }
}
