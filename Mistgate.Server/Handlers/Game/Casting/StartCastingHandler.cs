using Google.Protobuf;
using Mistgate.Game.Casting;
using Mistgate.Game.Objects;
using Mistgate.Game.World;
using Mistgate.GameData;
using Mistgate.Net;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.Casting;

/// <summary>
/// CLIENT_GAME_START_CASTING on a world object -> Objects.GatherService. Any other cast:
/// CLIENT_GAME_START_CASTING -> GAME_CLIENT_START_CASTING to the caster and observers; after the cast time
/// (OBJECT.CastingTime of casting_sub_type, default 3 s) GAME_CLIENT_CASTING_SUCCESS + GAME_CLIENT_END_CASTING follow
/// unless the cast was cancelled. A second cast while one runs fails with GAME_CLIENT_CASTING_FAIL.
/// </summary>
[Packet(PacketType.ClientGameStartCasting)]
public sealed class StartCastingHandler(CastingRegistry casts, WorldService world, GameTables data, GatherService gather)
    : PacketHandler<_packet_c_start_casting>
{
    private const float DefaultCastingSeconds = 3f;

    public override async Task HandleAsync(PacketContext ctx, _packet_c_start_casting req)
    {
        if (ctx.Session.CharacterId is not { } characterId)
        {
            return;
        }

        // Gathering / mining / chest / energy spot: the target is a world object of the caster's zone.
        if (world.Find(characterId) is { } caster && await gather.TryStartAsync(ctx, caster, req))
        {
            return;
        }

        if (casts.Current(characterId) is { } running && running.EndsAt > DateTime.UtcNow)
        {
            await ctx.SendAsync(PacketType.GameClientCastingFail, new _packet_s_casting_fail
            {
                CastingUserUid = (ulong)characterId,
                FailReason = (int)PacketError.CastingAlreadyCasting,
                CastingType = req.CastingType,
                CastingTargetUid = req.CastingTargetUid,
            });
            return;
        }

        var tableSeconds = data.Table("OBJECT").Find("ObjectId", req.CastingSubType)?.Float("CastingTime");
        var seconds = tableSeconds is > 0 and var configured ? configured : DefaultCastingSeconds;
        var duration = TimeSpan.FromSeconds(seconds);
        var cast = casts.Begin(
            characterId,
            req.CastingType,
            req.CastingTargetUid,
            req.CastingSubType,
            req.IsAutoCasting,
            duration);
        var player = world.Find(characterId);

        var start = new _packet_s_start_casting
        {
            CastingUserUid = (ulong)characterId,
            CastingTargetUid = req.CastingTargetUid,
            CastingTime = (int)(seconds * 1000),
            CastingType = req.CastingType,
            IsAutoCasting = req.IsAutoCasting,
            CastingSubType = (int)req.CastingSubType,
            Position = player?.Position ?? new _vector3(),
        };
        await ctx.SendAsync(PacketType.GameClientStartCasting, start);

        if (player is not null)
        {
            await world.BroadcastAsync(player, PacketType.GameClientStartCasting, start);
        }

        var session = ctx.Session;
        _ = Task.Run(() => CompleteAfterAsync(session, characterId, cast, duration));
    }

    private async Task CompleteAfterAsync(Session session, long characterId, CastingState cast, TimeSpan duration)
    {
        await Task.Delay(duration);

        // A cancelled or replaced cast has already been ended.
        if (casts.End(characterId, cast.Token) is null)
        {
            return;
        }

        try
        {
            var success = new _packet_s_casting_success
            {
                Uid = (ulong)characterId,
                CastingType = cast.Type,
                CastingTargetUid = cast.Target,
                IsAutoCasting = cast.Auto,
                CastingSubType = (int)cast.SubType,
            };
            await session.SendAsync((ushort)PacketType.GameClientCastingSuccess, success.ToByteArray());

            var end = new GAME_CLIENT_END_CASTING
            {
                CastingUserUid = (ulong)characterId,
                CastingType = cast.Type,
                IsAutoCasting = cast.Auto,
            };
            await session.SendAsync((ushort)PacketType.GameClientEndCasting, end.ToByteArray());

            if (world.Find(characterId) is { } player)
            {
                await world.BroadcastAsync(player, PacketType.GameClientEndCasting, end);
            }
        }
        catch
        {
            // The session closed meanwhile.
        }
    }
}
