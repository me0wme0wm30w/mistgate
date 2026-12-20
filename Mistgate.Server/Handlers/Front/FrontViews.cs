using Mistgate.Config;
using Mistgate.Domain.Characters;
using Mistgate.Game.World;
using Mistgate.Game.WorldServers;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Front;

public static class FrontViews
{
    /// <summary>
    /// Server list entry. The client converts it: recommend/new/non_pk = value != 0, but
    /// user_connect and character_create are BLOCK flags (client "can connect" = user_connect == 0, "can create" =
    /// character_create == 0). The client shows "Under maintenance" (message 530) unless State == 2 and connecting is
    /// allowed, and "Unable to create" (531) when creating is blocked and the account has no character there.
    /// Congestion picks the load icon (1, 2, else 3).
    /// </summary>
    public const int OpenState = 2;

    /// <summary>WORLD_INFO.state of a closed world (anything but 2 = maintenance).</summary>
    public const int ClosedState = 1;

    private const int BusyOnlineCount = 500;
    private const int CrowdedOnlineCount = 1500;

    /// <summary>One configured world as a server-list entry; congestion from its online player count.</summary>
    public static WORLD_INFO World(WorldRegistry worlds, WorldSettings settings, int online = 0)
    {
        return new WORLD_INFO
        {
            Index = settings.Id,
            State = settings.Open ? OpenState : ClosedState,
            Name = settings.Name,
            Ip = worlds.HostOf(settings.Id),
            Port = worlds.PortOf(settings.Id),
            RecommendServer = settings.Recommend ? 1 : 0,
            NewServer = settings.New ? 1 : 0,
            UserConnect = settings.Open ? 0 : 1,
            CharacterCreate = settings.CharacterCreate ? 0 : 1,
            Congestion = Congestion(online),
            NonPkServer = settings.NonPlayerKill ? 1 : 0,
        };
    }

    /// <summary>
    /// Every configured world for the server list (online counts: this node plus, in a cluster, the other nodes).
    /// </summary>
    public static IEnumerable<WORLD_INFO> Worlds(WorldRegistry worlds, WorldService world)
    {
        return worlds.All.Select(settings =>
        {
            var localOnline = world.Online.Count(player => player.PlayWorldId == settings.Id);
            return World(worlds, settings, localOnline + worlds.RemoteOnline(settings.Id));
        });
    }

    public static _front_world_character_info WorldCharacter(Character character)
    {
        var lastLogin = character.LastLoginAt is { } loginAt ? new DateTimeOffset(loginAt).ToUnixTimeSeconds() : 0;

        return new _front_world_character_info
        {
            WorldId = character.WorldId,
            ClassId = character.ClassId,
            Name = character.Name,
            Level = character.Level,
            LastLoginDate = (ulong)lastLogin,
        };
    }

    private static uint Congestion(int online)
    {
        if (online > CrowdedOnlineCount)
        {
            return 3u;
        }

        return online > BusyOnlineCount ? 2u : 1u;
    }
}
