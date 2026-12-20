using Google.Protobuf;
using Mistgate.Game.Combat;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>
/// Sector-based area of interest on top of a <see cref="Zone"/>: keeps every player's <see cref="AoiView"/> in line with
/// the entities in its 3x3 sectors and sends APPEAR (APPEAR_USER / APPEAR_NPC) for what came into view and
/// DISAPPEAR_ENTITY for what left. Player-player visibility is kept symmetric.
/// </summary>
public static class AoiVisibility
{
    /// <summary>Players that currently have <paramref name="subject"/> spawned.</summary>
    public static List<PlayerEntity> Watchers(Zone zone, AoiKey subject)
    {
        lock (zone.Aoi)
        {
            return zone.Players.Values
                .Where(p => AoiKey.Of(p) != subject)
                .Where(p => zone.Aoi.FindView(p.CharacterId)?.Known.Contains(subject) == true)
                .ToList();
        }
    }

    /// <summary>Entities a player has spawned right now (optionally of one entity type).</summary>
    public static List<IWorldEntity> KnownBy(Zone zone, PlayerEntity player, int entityType = 0)
    {
        List<AoiKey> keys;
        lock (zone.Aoi)
        {
            keys = zone.Aoi.FindView(player.CharacterId)?.Known.ToList() ?? [];
        }

        return keys
            .Where(k => entityType == 0 || k.EntityType == entityType)
            .Select(zone.Find)
            .OfType<IWorldEntity>()
            .ToList();
    }

    /// <summary>Mark entities as already shown to the player (they were sent by someone else, e.g. the monster spawner).</summary>
    public static void MarkKnown(Zone zone, PlayerEntity player, IEnumerable<IWorldEntity> shown)
    {
        lock (zone.Aoi)
        {
            var view = zone.Aoi.ViewOf(player.CharacterId);

            foreach (var entity in shown)
            {
                view.Known.Add(AoiKey.Of(entity));
                zone.Aoi.CellChanged(entity);
            }
        }
    }

    /// <summary>
    /// Re-evaluate what <paramref name="player"/> sees (enter, sector change, teleport): APPEAR for entities now in view,
    /// DISAPPEAR for those out of view; players on the other side get the mirror packets.
    /// </summary>
    public static async Task RefreshPlayerAsync(Zone zone, PlayerEntity player)
    {
        var playerKey = AoiKey.Of(player);
        var toPlayer = new List<(PacketType Id, IMessage Msg)>();
        var toOthers = new List<(PlayerEntity To, PacketType Id, IMessage Msg)>();

        lock (zone.Aoi)
        {
            var view = zone.Aoi.ViewOf(player.CharacterId);
            var inView = EntitiesInView(zone, player, playerKey);

            HideOutOfView(zone, player, playerKey, view, inView, toPlayer, toOthers);
            ShowNewlyInView(zone, player, playerKey, view, inView, toPlayer, toOthers);
        }

        foreach (var (id, message) in toPlayer)
        {
            await SendAsync(player, id, message);
        }

        foreach (var (to, id, message) in toOthers)
        {
            await SendAsync(to, id, message);
        }
    }

    /// <summary>Visible entities around <paramref name="player"/> (itself excluded). Caller holds the AOI lock.</summary>
    private static Dictionary<AoiKey, IWorldEntity> EntitiesInView(Zone zone, PlayerEntity player, AoiKey playerKey)
    {
        var inView = new Dictionary<AoiKey, IWorldEntity>();

        foreach (var entity in zone.Entities())
        {
            var key = AoiKey.Of(entity);
            if (key == playerKey || !entity.IsVisible || !zone.Aoi.InView(player.Position, entity.Position))
            {
                continue;
            }

            inView[key] = entity;

            if (entity is not PlayerEntity)
            {
                zone.Aoi.CellChanged(entity);
            }
        }

        return inView;
    }

    /// <summary>DISAPPEAR for what left the player's view; a player that left also stops seeing this one. Caller holds the AOI lock.</summary>
    private static void HideOutOfView(
        Zone zone,
        PlayerEntity player,
        AoiKey playerKey,
        AoiView view,
        Dictionary<AoiKey, IWorldEntity> inView,
        List<(PacketType Id, IMessage Msg)> toPlayer,
        List<(PlayerEntity To, PacketType Id, IMessage Msg)> toOthers)
    {
        var left = view.Known.Where(k => !inView.ContainsKey(k)).ToList();

        foreach (var key in left)
        {
            view.Known.Remove(key);
            toPlayer.Add(zone.Find(key)?.DisappearPacket(0) ?? Disappear(key, zone.Uid));

            if (key.EntityType == EntityTypes.User
                && zone.Players.GetValueOrDefault((long)key.Uid) is { } other
                && zone.Aoi.ViewOf(other.CharacterId).Known.Remove(playerKey))
            {
                toOthers.Add((other, PacketType.GameClientDisappearEntity, player.DisappearPacket(0).Msg));
            }
        }
    }

    /// <summary>APPEAR for what came into the player's view; a player that came in also sees this one. Caller holds the AOI lock.</summary>
    private static void ShowNewlyInView(
        Zone zone,
        PlayerEntity player,
        AoiKey playerKey,
        AoiView view,
        Dictionary<AoiKey, IWorldEntity> inView,
        List<(PacketType Id, IMessage Msg)> toPlayer,
        List<(PlayerEntity To, PacketType Id, IMessage Msg)> toOthers)
    {
        foreach (var (key, entity) in inView)
        {
            if (!view.Known.Add(key))
            {
                continue;
            }

            toPlayer.Add(entity.AppearPacket());

            if (entity is PlayerEntity other && zone.Aoi.ViewOf(other.CharacterId).Known.Add(playerKey))
            {
                var (id, appear) = player.AppearPacket();
                toOthers.Add((other, id, appear));
            }
        }
    }

    /// <summary>A non-player entity moved/changed: show or hide it for every player of the zone as needed.</summary>
    public static async Task RefreshEntityAsync(Zone zone, IWorldEntity entity)
    {
        var key = AoiKey.Of(entity);
        var sends = new List<(PlayerEntity To, PacketType Id, IMessage Msg)>();

        lock (zone.Aoi)
        {
            foreach (var player in zone.Players.Values)
            {
                var view = zone.Aoi.ViewOf(player.CharacterId);
                var shouldSee = entity.IsVisible && zone.Aoi.InView(player.Position, entity.Position);

                if (shouldSee && view.Known.Add(key))
                {
                    var (id, message) = entity.AppearPacket();
                    sends.Add((player, id, message));
                }
                else if (!shouldSee && view.Known.Remove(key))
                {
                    var (id, message) = entity.DisappearPacket(0);
                    sends.Add((player, id, message));
                }
            }
        }

        foreach (var (to, id, message) in sends)
        {
            await SendAsync(to, id, message);
        }
    }

    /// <summary>
    /// Zone broadcast filtered by the AOI: a packet about an entity goes to the players that see it (APPEAR: those in
    /// range, which then know it; DISAPPEAR: those that knew it); a player-bound packet also reaches that player;
    /// anything not entity-bound goes zone-wide. A monster that crossed into another sector is shown/hidden first.
    /// </summary>
    public static async Task SendAboutAsync(Zone zone, PacketType id, IMessage message)
    {
        if (AoiMessages.SubjectOf(message) is not { } key)
        {
            await SendManyAsync(zone.Players.Values.ToList(), id, message);
            return;
        }

        if (message is _packet_s_disappear_entity)
        {
            await SendManyAsync(ForgetEntity(zone, key), id, message);
            return;
        }

        var subject = zone.Find(key);
        if (subject is not null and not PlayerEntity && zone.Aoi.CellChanged(subject))
        {
            await RefreshEntityAsync(zone, subject);
        }

        List<PlayerEntity> recipients;
        if (message is _packet_s_appearNpc appear)
        {
            recipients = ShowToPlayersInRange(zone, key, subject, subject?.Position ?? appear.Loc);
        }
        else
        {
            recipients = Watchers(zone, key);

            if (key.EntityType == EntityTypes.User && zone.Players.GetValueOrDefault((long)key.Uid) is { } self)
            {
                recipients.Add(self);
            }
        }

        await SendManyAsync(recipients, id, message);
    }

    /// <summary>The players that knew <paramref name="key"/>, which now forget it (a non-player is dropped from the grid).</summary>
    private static List<PlayerEntity> ForgetEntity(Zone zone, AoiKey key)
    {
        lock (zone.Aoi)
        {
            var knewIt = zone.Players.Values
                .Where(p => zone.Aoi.FindView(p.CharacterId)?.Known.Remove(key) == true)
                .ToList();

            if (key.EntityType != EntityTypes.User)
            {
                zone.Aoi.Forget(key);
            }

            return knewIt;
        }
    }

    /// <summary>The players in range of <paramref name="at"/>, which now know <paramref name="key"/>.</summary>
    private static List<PlayerEntity> ShowToPlayersInRange(Zone zone, AoiKey key, IWorldEntity? subject, _vector3 at)
    {
        lock (zone.Aoi)
        {
            var inRange = zone.Players.Values.Where(p => zone.Aoi.InView(p.Position, at)).ToList();

            foreach (var player in inRange)
            {
                zone.Aoi.ViewOf(player.CharacterId).Known.Add(key);
            }

            if (subject is not null)
            {
                zone.Aoi.CellChanged(subject);
            }

            return inRange;
        }
    }

    private static (PacketType, IMessage) Disappear(AoiKey key, long zoneUid)
    {
        var message = new _packet_s_disappear_entity
        {
            Uid = key.Uid,
            EntityType = key.EntityType,
            ZoneUid = (ulong)zoneUid,
        };

        return (PacketType.GameClientDisappearEntity, message);
    }

    private static async Task SendManyAsync(IEnumerable<PlayerEntity> to, PacketType id, IMessage message)
    {
        var body = message.ToByteArray();

        foreach (var player in to)
        {
            try
            {
                await player.Session.SendAsync((ushort)id, body);
            }
            catch
            {
                // The peer went away; its session close removes it from the world.
            }
        }
    }

    private static async Task SendAsync(PlayerEntity to, PacketType id, IMessage message)
    {
        try
        {
            await to.Session.SendAsync((ushort)id, message.ToByteArray());
        }
        catch
        {
            // The peer went away; its session close removes it from the world.
        }
    }
}
