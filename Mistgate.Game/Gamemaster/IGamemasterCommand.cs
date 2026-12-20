using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Gamemaster;

/// <summary>
/// One GM chat slash command (GamemasterCommandService dispatches by
/// <see cref="GamemasterCommandAttribute.Name"/>; created per use from the packet's scope, so it may take scoped
/// services).
/// </summary>
public interface IGamemasterCommand
{
    /// <summary>Runs the command for <paramref name="me"/>; returns the text echoed back to the GM.</summary>
    Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args);
}
