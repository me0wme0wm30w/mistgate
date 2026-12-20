using Mistgate.Game.Characters;
using Mistgate.Game.Instances;
using Mistgate.Game.Stats;
using Mistgate.Game.WorldServers;
using Mistgate.Net.Handling;
using Mistgate.Protocol;
using PlayerCharacter = Mistgate.Domain.Characters.Character;

namespace Mistgate.Server.Handlers.Game.Enter;

/// <summary>
/// CLIENT_GAME_NOTIFY_WARP_READY (_packet_c_warpZone {uid, uid_um}) -> GAME_CLIENT_WARP_START: which stage to load
/// and where the character stands. Sent right after character select on the same Gateway socket.
/// </summary>
[Packet(PacketType.ClientGameNotifyWarpReady)]
public sealed class NotifyWarpReadyHandler(
    CharacterService characters,
    CharacterStatsService stats,
    InstanceRegistry instances,
    InstanceExitService instanceFlow,
    ExpBoosterRegistry booster,
    WorldRegistry worlds)
    : PacketHandler<_packet_c_warpZone>
{
    public override async Task HandleAsync(PacketContext ctx, _packet_c_warpZone req)
    {
        var requestedId = req.Uid != 0 ? (long)req.Uid : (long)req.UidUm;
        var character = await characters.FindAsync(requestedId != 0 ? requestedId : ctx.Session.CharacterId ?? 0);

        // the uid comes from the client: only the session's authenticated account may enter with it
        if (character is not null && character.AccountId != ctx.Session.AccountId)
        {
            character = null;
        }

        if (character is null)
        {
            ctx.Log.LogWarning("game: warp ready for unknown character {Id}", requestedId);

            await ctx.SendAsync(PacketType.GameClientWarpFail, new _packet_game_client_warp_fail());
            return;
        }

        ctx.Session.CharacterId = character.Id;

        // saved inside a dungeon whose instance is gone -> escape position
        await instanceFlow.ResolveLoginAsync(character);

        ctx.Log.LogInformation(
            "game: {Name} enters stage {Stage} at ({X},{Y},{Z})",
            character.Name,
            character.Location.StageId,
            character.Location.X,
            character.Location.Y,
            character.Location.Z);

        // persists CombatPoint, clamps vitals to the computed maxima
        var state = await stats.RefreshAsync(character.Id);
        var warp = await WarpStartAsync(character, state);

        await ctx.SendAsync(warp);
    }

    private async Task<GAME_CLIENT_WARP_START> WarpStartAsync(PlayerCharacter character, CharacterStats? state)
    {
        var playWorld = worlds.PlayWorldOf(character.Id, character.WorldId);

        var warp = new GAME_CLIENT_WARP_START
        {
            CharInfo = new _characterInfo
            {
                StageID = character.Location.StageId,
                Loc = new _vector3 { X = character.Location.X, Y = character.Location.Y, Z = character.Location.Z },
                ClassId = (uint)character.ClassId,
                WorldId = (uint)character.WorldId,
                Exp = character.Exp,
                CurrentHp = (uint)character.Vitals.Hp,
                CurrentMana = (uint)character.Vitals.Mana,
                CurrentVigor = (uint)character.Vitals.Vigor,
                CurrentRage = (uint)character.Vitals.Rage,
                ExpBoosterLeftTime = (uint)Math.Max(0, await booster.LeftAsync(character.Id)),
            },
            CombatPoint = character.CombatPoint,
            ZoneUid = (ulong)instances.ZoneUidFor(character.Id, character.Location.StageId, playWorld),
        };

        if (state is not null)
        {
            warp.Stat.AddRange(CharacterStatsService.StatInfos(state));
        }

        return warp;
    }
}
