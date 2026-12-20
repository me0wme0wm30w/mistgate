using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Characters;

/// <summary>
/// What players around a character see of who it is: the guild name plate and the titles its appear carries, and the
/// field broadcasts that update those already watching when one of them changes.
/// </summary>
public sealed class FieldIdentityService(GuildService guilds, ProfileService profiles, WorldService world)
{
    /// <summary>Fills the guild plate and titles of a player about to enter its zone.</summary>
    public async Task LoadAsync(PlayerEntity player)
    {
        if (await guilds.MineAsync(player.CharacterId) is { } mine)
        {
            player.Guild = GuildService.NameUi(mine.Guild);
        }

        if (await profiles.FindAsync(player.CharacterId) is { } profile)
        {
            player.CustomTitle = ShownCustomTitle(profile);
            player.EndlessTitleId = profile.EndlessTitleId;
            player.EndlessTitleBg = profile.EndlessTitleBg;
        }
    }

    /// <summary>The character joined or founded <paramref name="guild"/>.</summary>
    public Task GuildJoinedAsync(long characterId, Guild guild)
    {
        var plate = GuildService.NameUi(guild);
        if (world.Find(characterId) is { } player)
        {
            player.Guild = plate;
        }

        var broadcast = new GAME_CLIENT_GUILD_JOIN_FIELD_BROADCAST { Uid = (ulong)characterId, GuildInfo = plate };

        return guilds.FieldBroadcastAsync(characterId, PacketType.GameClientGuildJoinFieldBroadcast, broadcast);
    }

    /// <summary>The character left its guild (left, kicked or the guild was disbanded).</summary>
    public Task GuildLeftAsync(long characterId)
    {
        if (world.Find(characterId) is { } player)
        {
            player.Guild = null;
        }

        var broadcast = new GAME_CLIENT_GUILD_MEMBER_LEAVE_FIELD_BROADCAST { Uid = (ulong)characterId };

        return guilds.FieldBroadcastAsync(characterId, PacketType.GameClientGuildMemberLeaveFieldBroadcast, broadcast);
    }

    /// <summary>The guild's name or mark changed: every member's plate and the players around them.</summary>
    public async Task GuildRenamedAsync(Guild guild, IEnumerable<long> memberIds)
    {
        var plate = GuildService.NameUi(guild);
        var broadcast = new GAME_CLIENT_GUILD_NAME_CHANGE_FIELD_BROADCAST { GuildInfo = plate };

        foreach (var memberId in memberIds)
        {
            if (world.Find(memberId) is { } player)
            {
                player.Guild = plate;
            }

            await guilds.FieldBroadcastAsync(memberId, PacketType.GameClientGuildNameChangeFieldBroadcast, broadcast);
        }
    }

    /// <summary>The character selected another endless title: its plate and the players who see it.</summary>
    public async Task EndlessTitleChangedAsync(long characterId, int titleId, int titleBg)
    {
        if (world.Find(characterId) is not { } player)
        {
            return;
        }

        player.EndlessTitleId = titleId;
        player.EndlessTitleBg = titleBg;

        var broadcast = new GAME_CLIENT_ENDLESS_TITLE_CHANGE_FIELD_BROADCAST
        {
            UserUid = (ulong)characterId,
            TitleId = titleId,
            TitleBg = titleBg,
        };
        await world.BroadcastAsync(player, PacketType.GameClientEndlessTitleChangeFieldBroadcast, broadcast);
    }

    /// <summary>The custom title or its visibility changed; players who see the character next get the new one.</summary>
    public void CustomTitleChanged(CharacterProfile profile)
    {
        if (world.Find(profile.CharacterId) is { } player)
        {
            player.CustomTitle = ShownCustomTitle(profile);
        }
    }

    private static string ShownCustomTitle(CharacterProfile profile) =>
        profile.CustomTitleShow ? profile.CustomTitle : "";
}
