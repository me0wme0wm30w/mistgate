using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Quest;

/// <summary>CLIENT_GAME_START_QUEST_CINEMATIC: a step's cutscene/movie started (client side). No reply.</summary>
[NoServerEffect("Cutscene start is client-side; quest progress comes with the following QUEST_ACTION / COMPLETE_QUEST.")]
[Packet(PacketType.ClientGameStartQuestCinematic)]
public sealed class StartQuestCinematicHandler : PacketHandler<CLIENT_GAME_START_QUEST_CINEMATIC>
{
    public override Task HandleAsync(PacketContext ctx, CLIENT_GAME_START_QUEST_CINEMATIC req) => Task.CompletedTask;
}
