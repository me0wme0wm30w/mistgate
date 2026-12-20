using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.World.Party;

/// <summary>
/// CLIENT_WORLD_FIND_PARTY_LIST -> FIND_PARTY_LIST_START {counts} + FIND_PARTY_LIST {open parties} +
/// FIND_PARTY_LIST_END.
/// </summary>
[Packet(PacketType.ClientWorldFindPartyList)]
public sealed class FindPartyListHandler(PartyService party, WorldService world)
    : PacketHandler<CLIENT_WORLD_FIND_PARTY_LIST>
{
    private const int PartiesPerPacket = 20;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_WORLD_FIND_PARTY_LIST req)
    {
        var characterId = ctx.Session.CharacterId ?? 0;
        var found = party.Find(req.PartyStageType, req.StartSearchLevel, req.EndSearchLevel, characterId);
        var allOpen = party.Find(0, 0, 0, characterId);

        var start = new WORLD_CLIENT_FIND_PARTY_LIST_START
        {
            PartyStageType = req.PartyStageType,
            IsGuildParty = req.IsGuildParty,
            NormalPartyCount = (uint)allOpen.Count(openParty => openParty.Attribute.PartyStageType == 0),
            PartyDungeonCount = (uint)allOpen.Count(openParty => openParty.Attribute.PartyStageType != 0),
            BossDungeonCount = 0,
            GuildPartyCount = 0,
            HellDungeonCount = 0,
        };
        await ctx.SendAsync(PacketType.WorldClientFindPartyListStart, start);

        if (!req.IsGuildParty)
        {
            foreach (var chunk in found.Chunk(PartiesPerPacket))
            {
                var list = new WORLD_CLIENT_FIND_PARTY_LIST
                {
                    PartyStageType = req.PartyStageType,
                    IsGuildParty = req.IsGuildParty,
                };
                list.FindPartyList.AddRange(chunk.Select(openParty => PartyViews.Total(openParty, world)));
                await ctx.SendAsync(PacketType.WorldClientFindPartyList, list);
            }
        }

        var end = new WORLD_CLIENT_FIND_PARTY_LIST_END
        {
            PartyStageType = req.PartyStageType,
            IsGuildParty = req.IsGuildParty,
        };
        await ctx.SendAsync(PacketType.WorldClientFindPartyListEnd, end);
    }
}
