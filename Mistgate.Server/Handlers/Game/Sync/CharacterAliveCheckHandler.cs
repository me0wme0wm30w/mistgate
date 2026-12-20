using Mistgate.Game.Characters;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Sync;

/// <summary>
/// CLIENT_GAME_CHARACTER_ALIVE_CHECK -> GAME_CLIENT_CHARACTER_ALIVE_CHECK: live HP (world entity) and stored vitals.
/// </summary>
[Packet(PacketType.ClientGameCharacterAliveCheck)]
public sealed class CharacterAliveCheckHandler(WorldService world, CharacterService characters)
    : PacketHandler<CLIENT_GAME_CHARACTER_ALIVE_CHECK>
{
    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_CHARACTER_ALIVE_CHECK req)
    {
        if (ctx.Session.CharacterId is not { } characterId
            || await characters.FindAsync(characterId) is not { } character)
        {
            return;
        }

        var hp = world.Find(characterId)?.Hp ?? character.Vitals.Hp;

        var reply = new GAME_CLIENT_CHARACTER_ALIVE_CHECK
        {
            Alive = hp > 0,
            Uid = (ulong)characterId,
            Hp = (uint)Math.Max(0, hp),
            Mana = (uint)character.Vitals.Mana,
            Vigor = (uint)character.Vitals.Vigor,
            Rage = (uint)character.Vitals.Rage,
        };
        await ctx.SendAsync(PacketType.GameClientCharacterAliveCheck, reply);
    }
}
