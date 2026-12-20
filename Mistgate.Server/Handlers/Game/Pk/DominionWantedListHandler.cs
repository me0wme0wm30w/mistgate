using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Dominions;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Pk;

/// <summary>
/// CLIENT_GAME_DOMINION_WANTED_LIST -> GAME_CLIENT_DOMINION_WANTED_LIST_START, one GAME_CLIENT_DOMINION_WANTED_LIST
/// page with the active dominion wanted targets (DominionWanted), GAME_CLIENT_DOMINION_WANTED_LIST_END.
/// </summary>
[Packet(PacketType.ClientGameDominionWantedList)]
public sealed class DominionWantedListHandler(GameDbContext db, WorldService world)
    : PacketHandler<CLIENT_GAME_PK_WANTED_LIST>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_PK_WANTED_LIST req)
    {
        await ctx.SendAsync(PacketType.GameClientDominionWantedListStart, new GAME_CLIENT_DOMINION_WANTED_LIST_START());

        var now = DateTime.UtcNow;
        var wanted = await db.Set<DominionWanted>()
            .AsNoTracking()
            .Where(entry => entry.EndAt > now)
            .ToListAsync();

        if (wanted.Count > 0)
        {
            await ctx.SendAsync(PacketType.GameClientDominionWantedList, await BuildPageAsync(wanted));
        }

        await ctx.SendAsync(PacketType.GameClientDominionWantedListEnd, new GAME_CLIENT_DOMINION_WANTED_LIST_END());
    }

    private async Task<GAME_CLIENT_DOMINION_WANTED_LIST> BuildPageAsync(List<DominionWanted> wanted)
    {
        var targetIds = wanted.Select(entry => entry.TargetCharacterId).ToList();
        var targets = await db.Characters
            .AsNoTracking()
            .Where(character => targetIds.Contains(character.Id))
            .ToDictionaryAsync(character => character.Id);

        var page = new GAME_CLIENT_DOMINION_WANTED_LIST();
        foreach (var entry in wanted.Where(entry => targets.ContainsKey(entry.TargetCharacterId)))
        {
            var target = targets[entry.TargetCharacterId];
            page.WantedList.Add(new _dominion_wanted_info
            {
                DominionPkTid = (uint)entry.DominionPkTid,
                TargetUid = (ulong)target.Id,
                Nickname = target.Name,
                Class = target.ClassId,
                Combatpoint = target.CombatPoint,
                IsOnline = world.Find(target.Id) is not null,
                WantedEndTime = new DateTimeOffset(entry.EndAt, TimeSpan.Zero).ToUnixTimeSeconds(),
            });
        }

        return page;
    }
}
