using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Tutorial;

/// <summary>
/// CLIENT_GAME_TUTORIAL_CLEAR {tutorial_group_index} -> GAME_CLIENT_TUTORIAL_CLEAR: record the cleared tutorial group
/// (TUTORIAL table).
/// </summary>
[Packet(PacketType.ClientGameTutorialClear)]
public sealed class TutorialClearHandler(ProgressService progress) : PacketHandler<_packet_c_tutorial_clear>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_tutorial_clear req)
    {
        if (ctx.Session.CharacterId is not { } characterId) return;

        var group = (int)req.TutorialGroupIndex;
        if (progress.TutorialExists(group))
        {
            await progress.ClearTutorialAsync(characterId, group);
        }
        else
        {
            ctx.Log.LogWarning("tutorial: unknown group {Group}", group);
        }

        var reply = new _packet_s_tutorial_clear { TutorialGroupIndex = req.TutorialGroupIndex };
        await ctx.SendAsync(PacketType.GameClientTutorialClear, reply);
    }
}
