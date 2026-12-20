using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.Stats;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby;

/// <summary>
/// CLIENT_LOBBY_CREATE_CHARACTER -> LOBBY_CLIENT_CREATE_CHARACTER. New characters get the class template.
/// </summary>
[Packet(PacketType.ClientLobbyCreateCharacter)]
public sealed class CreateCharacterHandler(
    CharacterService characters,
    WorldRegistry worlds,
    CharacterStatsService stats)
    : PacketHandler<CLIENT_LOBBY_CREATE_CHARACTER>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_LOBBY_CREATE_CHARACTER req)
    {
        var reply = new LOBBY_CLIENT_CREATE_CHARACTER
        {
            ClassId = req.ClassId,
            NickName = req.NickName,
            HairColorIndex = req.HairColorIndex,
            ClothesColorIndex = req.ClothesColorIndex,
            CostumeInfo = req.CostumeInfo,
        };
        reply.CustomizeList.AddRange(req.CustomizeList);

        if (ctx.Session.AccountId is not { } accountId)
        {
            reply.Result = (int)PacketError.LoginNotExistCharacter;
            await ctx.SendAsync(reply);
            return;
        }

        var worldId = worlds.WorldOf(ctx.Session);
        if (worlds.Find(worldId) is { CharacterCreate: false })
        {
            reply.Result = (int)PacketError.LoginNotExistCharacter;
            await ctx.SendAsync(reply);
            return;
        }

        var customization = req.CustomizeList.Select(entry => new CustomizeEntry
        {
            Type = entry.Type,
            Value = entry.Value,
        });
        var (character, error) = await characters.CreateAsync(
            accountId,
            worldId,
            req.NickName,
            req.ClassId,
            req.HairColorIndex,
            req.ClothesColorIndex,
            req.CostumeInfo?.CostumeId ?? 0,
            customization);

        reply.Result = error switch
        {
            CreateCharacterError.None => 0,
            CreateCharacterError.NameTaken => (int)PacketError.LoginExitsNick,
            _ => (int)PacketError.LoginCustomizeElementVlaue,
        };

        if (character is not null)
        {
            await FillCreatedAsync(ctx, reply, character);
        }

        await ctx.SendAsync(reply);
    }

    private async Task FillCreatedAsync(PacketContext ctx, LOBBY_CLIENT_CREATE_CHARACTER reply, Character character)
    {
        reply.CharacterUid = (ulong)character.Id;
        reply.Stageindex = character.Location.StageId;

        // Start with full HP/MP for the class/level; the select screen shows the reply's power score.
        if (await stats.RefreshAsync(character.Id, fillVitals: true) is { } refreshed)
        {
            reply.Combatpoint = (int)refreshed.CombatPoint;
        }

        reply.CostumeId = character.CostumeId;
        reply.HairColorIndex = character.HairColorIndex;
        reply.ClothesColorIndex = character.ClothesColorIndex;

        ctx.Log.LogInformation(
            "lobby: created {Name} class {Class} id {Id}",
            character.Name,
            character.ClassId,
            character.Id);
    }
}
