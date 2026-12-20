using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Mastery;
using Mistgate.Game.Growth;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_MASTERY_DATA -> mastery slot levels and the mastery level-limit grade.</summary>
[Packet(PacketType.ClientGameCharacterMasteryData)]
public sealed class CharacterMasteryDataHandler(GameDbContext db, GrowthService growth)
    : PacketHandler<CLIENT_GAME_CHARACTER_MASTERY_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_MASTERY_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_MASTERY_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var slots = await db.Set<CharacterMastery>()
                .Where(mastery => mastery.CharacterId == characterId)
                .OrderBy(mastery => mastery.SlotIndex)
                .Select(mastery => new _character_mastery_slot
                {
                    SlotIndex = mastery.SlotIndex,
                    MasteryCount = mastery.MasteryCount,
                })
                .ToListAsync();
            reply.MasterySlotList.AddRange(slots);

            var levelLimit = await growth.FindAsync(characterId, GrowthKind.MasteryLimit, 0);
            reply.LevelLimitGrade = (uint)Math.Max(0, levelLimit?.Grade ?? 0);
        }

        await ctx.SendAsync(PacketType.GameClientCharacterMasteryData, reply);
    }
}
