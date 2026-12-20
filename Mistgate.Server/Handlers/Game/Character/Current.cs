using Mistgate.Game.Characters;
using Mistgate.Net.Handling;

namespace Mistgate.Server.Handlers.Game.Character;

/// <summary>Shared loader: the selected character with all its owned data.</summary>
internal static class Current
{
    public static async Task<Domain.Characters.Character?> LoadAsync(PacketContext ctx, CharacterService characters)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return null;
        }

        return await characters.LoadFullAsync(characterId);
    }
}
