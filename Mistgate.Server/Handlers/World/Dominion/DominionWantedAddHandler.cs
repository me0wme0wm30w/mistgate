using Mistgate.Domain.Characters;
using Mistgate.Domain.Dominions;
using Mistgate.Game;
using Mistgate.Game.Dominions;
using Mistgate.Game.Guilds;
using Mistgate.GameData;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Dominion;

/// <summary>
/// CLIENT_WORLD_DOMINION_WANTED_ADD -> WORLD_CLIENT_DOMINION_WANTED_ADD. A dominion-owning guild master declares a
/// player wanted (GUILD_DOMINION_PK_GRADE: cost from that dominion's tax, DominionPKDurationTime seconds,
/// DominionPKSimulteCnt at once).
/// </summary>
[Packet(PacketType.ClientWorldDominionWantedAdd)]
public sealed class DominionWantedAddHandler(DominionService dominions)
    : PacketHandler<CLIENT_WORLD_DOMINION_WANTED_ADD>
{
    private const int HistoryWanted = 5;
    private const int MinimumDurationSeconds = 60;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_DOMINION_WANTED_ADD req)
    {
        var response = new WORLD_CLIENT_DOMINION_WANTED_ADD
        {
            TargetUserUid = req.TargetUserUid,
            DominionPkTid = req.DominionPkTid,
        };
        var guilds = dominions.Guilds;

        var grade = guilds.Data.Table("GUILD_DOMINION_PK_GRADE").Find("DominionPKId", req.DominionPkTid);
        var mine = await guilds.MineAsync(ctx.Session.CharacterId);
        var dominion = mine is (var myGuild, _) ? (await dominions.OwnedByAsync(myGuild.Id)).FirstOrDefault() : null;
        var target = await dominions.CharacterAsync((long)req.TargetUserUid, req.TargetUserName);

        var error = await ValidateAndPayAsync(req, mine, dominion, grade, target);
        if (error != PacketError.None)
        {
            response.Result = GuildService.ErrorCode(error);
            await ctx.SendAsync(PacketType.WorldClientDominionWantedAdd, response);
            return;
        }

        var (guild, me) = mine!.Value;
        var wanted = await DeclareAsync(req, dominion!, guild.Id, me.CharacterId, grade!, target!);

        response.TargetUserUid = (ulong)target!.Id;
        response.DominionPkInfo = new _dominion_wanted_info_server
        {
            DominionPkTid = (uint)wanted.DominionPkTid,
            TargetUid = (ulong)wanted.TargetCharacterId,
            WantedStartTime = UnixTime.Seconds(wanted.StartAt),
            WantedEndTime = UnixTime.Seconds(wanted.EndAt),
        };

        await ctx.SendAsync(PacketType.WorldClientDominionWantedAdd, response);
    }

    /// <summary>Checks every rule in order; the tax is only spent once all the other checks pass.</summary>
    private async Task<PacketError> ValidateAndPayAsync(
        CLIENT_WORLD_DOMINION_WANTED_ADD req,
        (Domain.Guilds.Guild Guild, Domain.Guilds.GuildMember Member)? mine,
        Domain.Dominions.Dominion? dominion,
        CsvRow? grade,
        Character? target)
    {
        if (mine is not (var guild, var me))
        {
            return PacketError.DominionWantedAddFailNotExistGuild;
        }

        if (dominion is null)
        {
            return PacketError.DominionWantedAddFailNotMatchGuild;
        }

        if (me.Grade != GuildService.GradeMaster)
        {
            return PacketError.DominionWantedAddFailNotAuthority;
        }

        if (grade is null)
        {
            return PacketError.DominionWantedAddFail;
        }

        if (target is null)
        {
            return PacketError.DominionWantedAddFailNotExistUser;
        }

        var wantedSet = dominions.Guilds.Db.Set<DominionWanted>();
        if (await wantedSet.FindAsync(target.Id) is { } existing && existing.EndAt > DateTime.UtcNow)
        {
            return PacketError.DominionWantedAddFailAlreadyExistUser;
        }

        var activeOfThisGrade = wantedSet.Count(wanted =>
            wanted.GuildId == guild.Id
            && wanted.DominionPkTid == (int)req.DominionPkTid
            && wanted.EndAt > DateTime.UtcNow);
        if (activeOfThisGrade >= Math.Max(1, grade.Int("DominionPKSimulteCnt")))
        {
            return PacketError.DominionWantedAddFailCountOrver;
        }

        var cost = -grade.Long("DominionPKCostValue");
        if (await dominions.AddCurrencyAsync(dominion.Id, grade.Int("DominionPKCostType"), cost) is null)
        {
            return PacketError.DominionWantedAddFailNotEnoughTax;
        }

        return PacketError.None;
    }

    private async Task<DominionWanted> DeclareAsync(
        CLIENT_WORLD_DOMINION_WANTED_ADD req,
        Domain.Dominions.Dominion dominion,
        long guildId,
        long myCharacterId,
        CsvRow grade,
        Character target)
    {
        var wantedSet = dominions.Guilds.Db.Set<DominionWanted>();

        // An expired declaration on the same player is replaced.
        if (await wantedSet.FindAsync(target.Id) is { } expired)
        {
            wantedSet.Remove(expired);
        }

        var durationSeconds = Math.Max(MinimumDurationSeconds, grade.Int("DominionPKDurationTime"));
        var wanted = new DominionWanted
        {
            TargetCharacterId = target.Id,
            DominionPkTid = (int)req.DominionPkTid,
            GuildId = guildId,
            EndAt = DateTime.UtcNow.AddSeconds(durationSeconds),
        };
        wantedSet.Add(wanted);

        dominions.History(dominion.Id, guildId, HistoryWanted, history =>
        {
            history.WantedTid = (int)req.DominionPkTid;
            history.SenderId = myCharacterId;
            history.ReceiverId = target.Id;
            history.ReceiverName = target.Name;
        });
        await dominions.Guilds.SaveAsync();

        return wanted;
    }
}
