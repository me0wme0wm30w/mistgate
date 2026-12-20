using Mistgate.Game.Characters;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Login;

/// <summary>CLIENT_GAME_TUTORIAL_CLEAR_LIST -> cleared tutorial groups.</summary>
[Packet(PacketType.ClientGameTutorialClearList)]
public sealed class TutorialClearListHandler(ProgressService progress) : PacketHandler<_packet_c_tutorial_clear_list>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_tutorial_clear_list req)
    {
        var reply = new _packet_s_tutorial_clear_list();

        if (ctx.Session.CharacterId is { } characterId)
        {
            var tutorials = await progress.TutorialsAsync(characterId);
            reply.TutorialGroupIndexList.AddRange(tutorials.Select(tutorial => (uint)tutorial));
        }

        await ctx.SendAsync(PacketType.GameClientTutorialClearList, reply);
    }
}
