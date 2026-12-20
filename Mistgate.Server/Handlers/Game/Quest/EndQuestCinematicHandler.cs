using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>
/// CLIENT_GAME_END_QUEST_CINEMATIC: cutscene finished. The client follows up with QUEST_ACTION, which drives progress,
/// so nothing to do here.
/// </summary>
[NoServerEffect("Cutscene end is client-side; quest progress comes with the following QUEST_ACTION / COMPLETE_QUEST.")]
[Packet(PacketType.ClientGameEndQuestCinematic)]
public sealed class EndQuestCinematicHandler : PacketHandler<CLIENT_GAME_END_QUEST_CINEMATIC>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_END_QUEST_CINEMATIC req) => Task.CompletedTask;
}
