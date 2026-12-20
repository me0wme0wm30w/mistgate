using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Guild;

/// <summary>
/// CLIENT_WORLD_GUILD_GRADE_INFO_SET -> no client reply (WORLD_CLIENT_GUILD_GRADE_INFO_SET is not client-receivable).
/// The master renames a member grade; persisted per guild.
/// </summary>
[Packet(PacketType.ClientWorldGuildGradeInfoSet)]
public sealed class GuildGradeInfoSetHandler(GuildService guilds) : PacketHandler<CLIENT_WORLD_GUILD_GRADE_INFO_SET>
{
    private const int LowestGrade = 1;
    private const int HighestGrade = 4;
    private const int MaxGradeNameLength = 12;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_GUILD_GRADE_INFO_SET req)
    {
        if (await guilds.MineAsync(ctx.Session.CharacterId) is not (var guild, var me)) return;
        if (me.Grade != GuildService.GradeMaster) return;

        var validGrade = req.Grade is >= LowestGrade and <= HighestGrade;
        var validName = req.GradeName.Length is >= 1 and <= MaxGradeNameLength;
        if (!validGrade || !validName) return;

        var gradeNames = guilds.Db.Set<GuildGradeName>();
        var gradeName = await gradeNames
            .FirstOrDefaultAsync(entry => entry.GuildId == guild.Id && entry.Grade == (int)req.Grade);

        if (gradeName is null)
        {
            gradeNames.Add(new GuildGradeName { GuildId = guild.Id, Grade = (int)req.Grade, Name = req.GradeName });
        }
        else
        {
            gradeName.Name = req.GradeName;
        }

        await guilds.SaveAsync();
    }
}
