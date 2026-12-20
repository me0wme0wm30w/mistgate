using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_CHARACTER_PLAY_DATA -> all play-data counters (PLAYDATA) of the character.</summary>
[Packet(PacketType.ClientGameCharacterPlayData)]
public sealed class CharacterPlayDataHandler(ProgressService progress) : PacketHandler<CLIENT_GAME_CHARACTER_PLAY_DATA>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_PLAY_DATA req)
    {
        var reply = new GAME_CLIENT_CHARACTER_PLAY_DATA();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var playData = await progress.PlayDataAsync(characterId);

            reply.CharacterPlayDataList.AddRange(playData.Select(counter => new _character_play_data_info
            {
                PlayDataId = counter.PlayDataId,
                Count = counter.Count,
            }));
        }

        await ctx.SendAsync(PacketType.GameClientCharacterPlayData, reply);
    }
}
