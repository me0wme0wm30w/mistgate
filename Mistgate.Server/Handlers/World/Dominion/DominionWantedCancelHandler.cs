using Mistgate.Domain.Dominions;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_WANTED_CANCEL -> WORLD_CLIENT_DOMINION_WANTED_CANCEL. The declaring guild's master withdraws a
/// wanted declaration.
/// </summary>
[Packet(PacketType.ClientWorldDominionWantedCancel)]
public sealed class DominionWantedCancelHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_WANTED_CANCEL>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_WANTED_CANCEL req)
    {
        var response = new WORLD_CLIENT_DOMINION_WANTED_CANCEL { TargetUserUid = req.TargetUserUid };
        var guilds = dominions.Guilds;
        var wantedSet = guilds.Db.Set<DominionWanted>();

        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me))
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionWantedCancelFailNotExistGuild);
        }
        else if (me.Grade != GuildService.GradeMaster)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionWantedCancelFailNotAuthority);
        }
        else if (await wantedSet.FindAsync((long)req.TargetUserUid) is not { } wanted)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionWantedCancelFailNotExistUser);
        }
        else if (wanted.GuildId != guild.Id)
        {
            response.Result = GuildService.ErrorCode(PacketError.DominionWantedCancelFailNotMatchGuild);
        }
        else
        {
            wantedSet.Remove(wanted);
            await guilds.SaveAsync();
        }

        await ctx.SendAsync(PacketType.WorldClientDominionWantedCancel, response);
    }
}
