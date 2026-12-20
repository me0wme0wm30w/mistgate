using Google.Protobuf;
using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Characters;
using Mistgate.Game.Cluster;
using Mistgate.Game.HuntingSquad;
using Mistgate.Game.Party;
using Mistgate.Game.World;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Chatting;

/// <summary>
/// Who hears a chat line: the channel's members online on this node, and (in a cluster) the members playing on other nodes.
/// </summary>
internal sealed class ChatAudience(
    GameDbContext db,
    PresenceService presence,
    PartyRegistry parties,
    HuntingSquadRegistry squads,
    ClusterDeliveryRegistry cluster)
{
    /// <summary>Who receives a message of <paramref name="channel"/> sent by <paramref name="sender"/> (sender included).</summary>
    public async Task<List<PlayerEntity>> RecipientsAsync(PlayerEntity sender, int channel)
    {
        var recipients = channel switch
        {
            // The world channel is the world the sender plays on.
            ChatChannel.World => await presence.AllOnlineAsync(PresenceService.PlayWorld(sender)),
            ChatChannel.Party => OnlinePlayers(PartyMemberIds(sender.CharacterId)),
            ChatChannel.Squad => OnlinePlayers(SquadMemberIds(sender.CharacterId)),
            ChatChannel.Guild => OnlinePlayers(await GuildMemberIdsAsync(sender.CharacterId, withAllies: false)),
            ChatChannel.Alliance => OnlinePlayers(await GuildMemberIdsAsync(sender.CharacterId, withAllies: true)),
            ChatChannel.System => [],
            _ => presence.Nearby(sender).ToList(),
        };

        if (recipients.All(player => player.CharacterId != sender.CharacterId))
        {
            recipients.Add(sender);
        }

        return recipients;
    }

    /// <summary>
    /// Cluster: the channel members that play on other nodes. Clan / alliance / party / squad members not on this node get the line in
    /// one fan-out; a world channel goes to the node hosting that world (nothing when it is this node).
    /// </summary>
    public async Task ShareWithOtherNodesAsync(PlayerEntity sender, int channel, GAME_CLIENT_CHATMSG packet, HashSet<long> blockers)
    {
        if (!cluster.Active)
        {
            return;
        }

        if (channel == ChatChannel.World)
        {
            var world = PresenceService.PlayWorld(sender);
            await cluster.BroadcastAsync(world, PacketType.GameClientChatmsg, packet.ToByteArray(), blockers);
            return;
        }

        var members = channel switch
        {
            ChatChannel.Guild => await GuildMemberIdsAsync(sender.CharacterId, withAllies: false),
            ChatChannel.Alliance => await GuildMemberIdsAsync(sender.CharacterId, withAllies: true),
            ChatChannel.Party => PartyMemberIds(sender.CharacterId),
            ChatChannel.Squad => SquadMemberIds(sender.CharacterId),
            _ => [],
        };

        var remoteMembers = members
            .Where(id => presence.Online(id) is null && !blockers.Contains(id))
            .ToList();

        await cluster.FanOutAsync(remoteMembers, PacketType.GameClientChatmsg, packet);
    }

    public Task<long?> GuildIdOfAsync(long characterId) =>
        db.Set<GuildMember>()
            .Where(member => member.CharacterId == characterId)
            .Select(member => (long?)member.GuildId)
            .FirstOrDefaultAsync();

    private List<long> PartyMemberIds(long characterId) =>
        parties.Of(characterId)?.Snapshot().Select(member => member.CharacterId).ToList() ?? [];

    private List<long> SquadMemberIds(long characterId) =>
        squads.Of(characterId)?.Snapshot().Select(member => member.CharacterId).ToList() ?? [];

    private List<PlayerEntity> OnlinePlayers(IEnumerable<long> characterIds) =>
        characterIds.Select(presence.Online).OfType<PlayerEntity>().ToList();

    /// <summary>Every member of the sender's guild (plus allied guilds' members for alliance chat), online or not.</summary>
    private async Task<List<long>> GuildMemberIdsAsync(long characterId, bool withAllies)
    {
        if (await GuildIdOfAsync(characterId) is not { } guildId)
        {
            return [];
        }

        var guildIds = new List<long> { guildId };

        if (withAllies)
        {
            var allies = await db.Set<GuildRelation>()
                .Where(relation => relation.GuildId == guildId && relation.Kind == GuildRelationKind.Alliance)
                .Select(relation => relation.TargetGuildId)
                .ToListAsync();

            guildIds.AddRange(allies);
        }

        return await db.Set<GuildMember>()
            .Where(member => guildIds.Contains(member.GuildId))
            .Select(member => member.CharacterId)
            .ToListAsync();
    }
}
