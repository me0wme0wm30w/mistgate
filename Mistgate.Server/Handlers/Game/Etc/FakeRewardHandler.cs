using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Etc;

/// <summary>CLIENT_GAME_FAKE_REWARD: client-side display-only reward notice (no grant); logged (no reply id).</summary>
[NoServerEffect("Client-side display-only reward notice: nothing is granted and the client does not receive GAME_CLIENT_FAKE_REWARD.")]
[Packet(PacketType.ClientGameFakeReward)]
public sealed class FakeRewardHandler : PacketHandler<_packet_c_fake_reward>
{
    public override Task HandleAsync(PacketContext ctx, _packet_c_fake_reward req)
    {
        ctx.Log.LogDebug("fake reward {Id} shown to {Character}", req.Id, ctx.Session.CharacterId);

        return Task.CompletedTask;
    }
}
