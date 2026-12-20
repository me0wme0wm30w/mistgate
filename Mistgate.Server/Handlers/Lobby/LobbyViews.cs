using Mistgate.Domain.Characters;
using Mistgate.Game.Characters;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Lobby;

public static class LobbyViews
{
    public static _characterInfo_login_global Character(Character character)
    {
        var lastLogin = character.LastLoginAt is { } loginAt ? new DateTimeOffset(loginAt).ToUnixTimeSeconds() : 0;

        var info = new _characterInfo_login_global
        {
            EClass = character.ClassId,
            Level = character.Level,
            NickName = character.Name,
            Exp = character.Exp,
            CombatPoint = character.CombatPoint,
            StageID = character.Location.StageId,
            PlaytimeSec = character.PlaytimeSeconds,
            CostumeID = character.CostumeId,
            HairColorIndex = character.HairColorIndex,
            ClothesColorIndex = character.ClothesColorIndex,
            CharacterUid = (ulong)character.Id,
            LastLoginTime = lastLogin,
        };
        info.CustomizeList.AddRange(character.Customization.Select(entry => new customize_info
        {
            Type = entry.Type,
            Value = entry.Value,
        }));

        return info;
    }

    /// <summary>
    /// Character list of the session's world (Front world select / transit). NB: the client receives it on
    /// LOBBY_CLIENT_CHARACTER_LIST_ALL (13005) with the _GLOBAL message; it ignores the namesake id 55920.
    /// </summary>
    public static async Task SendCharacterListAsync(PacketContext ctx, CharacterService characters, WorldRegistry worlds)
    {
        var reply = new LOBBY_CLIENT_CHARACTER_LIST_ALL_GLOBAL
        {
            ServerCurrentTime = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            VoiceDownloadState = 1,
        };

        if (ctx.Session.AccountId is { } accountId)
        {
            var list = await characters.ListAsync(accountId, worlds.WorldOf(ctx.Session));
            reply.CharacterInfoLogin.AddRange(list.Select(Character));
        }

        await ctx.SendAsync(PacketType.LobbyClientCharacterListAll, reply);
    }
}
