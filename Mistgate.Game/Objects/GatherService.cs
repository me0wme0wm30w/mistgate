using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Game.Achievements;
using Mistgate.Game.Casting;
using Mistgate.Game.Combat;
using Mistgate.Game.Costs;
using Mistgate.Game.PlayerKill;
using Mistgate.Game.Rewards;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Game.Objects;

/// <summary>
/// Gathering / mining / chests / meditation (energy spots) on world objects (<see cref="WorldObjectRegistry"/>):
///   CLIENT_GAME_START_CASTING {casting_target_uid = object uid} -> checks (object present, in InteractionRange,
///   not already casting, a free use left, energy below LEVEL.MeditationMaxSpirit for energy spots) -> GAME_CLIENT_START_CASTING
///   to the caster and its observers; after OBJECT.CastingTime (same unix-ms clock as casting_start_time / server time):
///   GAME_CLIENT_CASTING_SUCCESS + GAME_CLIENT_END_CASTING, the reward (FixedDropItemId + one DROP_ITEM roll of DropItemId:
///   items, Energy MoneyId 11, Darksteel...) as GAME_CLIENT_ACTIVATE_OBJECT_REWARD + inventory/currency pushes, the object's
///   new use count (GAME_CLIENT_OBJECT_UPDATE_USE_COUNT) to everyone who sees it, and when used up
///   GAME_CLIENT_CHANGE_OBJECT_STATE + DISAPPEAR until it respawns; quest missions and the gathering play-data counters
///   advance. Failures: CASTING_FAIL.
/// A death drop object (<see cref="DeathDrop"/>) gives its goods instead, by the rules of <see cref="DeathDropRegistry"/>,
/// and does not count as gathering.
/// </summary>
public sealed class GatherService(
    WorldObjectRegistry objects,
    CastingRegistry casts,
    WorldService world,
    IServiceScopeFactory scopes,
    DeathDropRegistry drops,
    ILogger<GatherService> log)
{
    /// <summary>Distance tolerance on top of OBJECT.InteractionRange (client position lag, object radius).</summary>
    public const float RangeSlack = 300;

    /// <summary>Handles the cast when it targets a world object of the caster's zone; false = not an object (generic cast).</summary>
    public async Task<bool> TryStartAsync(PacketContext ctx, PlayerEntity player, _packet_c_start_casting req)
    {
        if (world.ZoneOf(player) is not { } zone || objects.Find(zone, req.CastingTargetUid) is not { } target)
        {
            return false;
        }

        var characterId = player.CharacterId;

        var error = await CheckAsync(ctx, player, target);
        var now = WorldObjectRegistry.NowMs;
        if (error == 0)
        {
            error = TryClaimUse(target, characterId, now);
        }

        if (error != 0)
        {
            await FailAsync(ctx.Session, characterId, req.CastingType, target.Uid, error);
            return true;
        }

        var castMilliseconds = (int)(target.Def.CastingSeconds * 1000);
        var cast = casts.Begin(
            characterId,
            req.CastingType,
            target.Uid,
            (uint)target.ObjectId,
            req.IsAutoCasting,
            TimeSpan.FromMilliseconds(castMilliseconds));

        var start = new _packet_s_start_casting
        {
            CastingUserUid = (ulong)characterId,
            CastingTargetType = WorldObject.ObjectEntityType,
            CastingTargetUid = target.Uid,
            CastingTime = castMilliseconds,
            CastingType = req.CastingType,
            IsAutoCasting = req.IsAutoCasting,
            CastingSubType = (int)req.CastingSubType,
            Position = player.Position,
        };
        await ctx.SendAsync(PacketType.GameClientStartCasting, start);
        await world.BroadcastAsync(player, PacketType.GameClientStartCasting, start);

        ScheduleCompletion(ctx.Session, characterId, cast, zone, target, now + castMilliseconds);

        return true;
    }

    /// <summary>The cast was cancelled (CLIENT_GAME_CANCEL_CASTING / moved / replaced): free its use slot on the object.</summary>
    public void Cancelled(PlayerEntity player, CastingState? cast)
    {
        if (cast is null || world.ZoneOf(player) is not { } zone || objects.Find(zone, cast.Target) is not { } target)
        {
            return;
        }

        ReleaseUse(target, player.CharacterId);
    }

    /// <summary>Cast time is over (runs in its own scope): use the object, reward, broadcast.</summary>
    public async Task CompleteAsync(
        Session session, long characterId, CastingState cast, Zone zone, WorldObject worldObject, IServiceProvider services)
    {
        // Cancelled or replaced meanwhile.
        if (casts.End(characterId, cast.Token) is null)
        {
            return;
        }

        var ctx = new PacketContext(session, default, services, log);
        var player = world.Find(characterId);
        if (player is null || player.ZoneUid != zone.Uid)
        {
            ReleaseUse(worldObject, characterId);
            return;
        }

        if (PlanarMath.Dist(player.Position, worldObject.Position) > worldObject.Def.InteractionRange + RangeSlack * 2)
        {
            ReleaseUse(worldObject, characterId);
            await FailAsync(session, characterId, cast.Type, worldObject.Uid, (int)PacketError.CastingOverDistance);
            return;
        }

        if (!objects.Consume(worldObject, characterId, out var depleted))
        {
            await FailAsync(session, characterId, cast.Type, worldObject.Uid, (int)PacketError.CastingDeletedObject);
            return;
        }

        var bag = await services.GetRequiredService<GatherRewardService>().GrantAsync(player, worldObject);

        await SendCastEndAsync(ctx, player, cast, worldObject);
        await SendRewardAsync(ctx, characterId, worldObject, bag);
        await SendObjectStateAsync(zone, player, worldObject, depleted);

        log.LogInformation(
            "gather: {Name} used object {Object} ({Uid}) -> {Left}/{Max} left, items {Items}, costs {Costs}",
            player.Name,
            worldObject.ObjectId,
            worldObject.Uid,
            worldObject.RemainingUses,
            worldObject.MaxUses,
            bag.Granted.Count,
            bag.GrantedCosts.Count);

        if (worldObject.Drop is null)
        {
            var moneyId = bag.GrantedCosts.FirstOrDefault()?.CostType ?? 0;
            await services.GetRequiredService<PlayDataService>()
                .GatheredAsync(ctx, characterId, worldObject.Def.GatherType, moneyId, zone.StageId);

            await ObjectUseHooks.AfterUseAsync(ctx, player, zone, worldObject);
        }
    }

    private async Task<int> CheckAsync(PacketContext ctx, PlayerEntity player, WorldObject target)
    {
        if (!target.IsVisible)
        {
            return (int)PacketError.CastingDeletedObject;
        }

        if (target.Inert)
        {
            return (int)PacketError.CastingDeactivateObject;
        }

        if (PlanarMath.Dist(player.Position, target.Position) > target.Def.InteractionRange + RangeSlack)
        {
            return (int)PacketError.CastingOverDistance;
        }

        if (casts.Current(player.CharacterId) is { } running && running.EndsAt > DateTime.UtcNow)
        {
            return (int)PacketError.CastingAlreadyCasting;
        }

        if (player.Hp <= 0)
        {
            return (int)PacketError.CastingUnableActionState;
        }

        if (target.Drop is { } drop)
        {
            return drops.Check(player.CharacterId, drop, DateTime.UtcNow);
        }

        if (world.ZoneOf(player) is { } zone && await ObjectUseHooks.CheckAsync(ctx.Services, player, zone, target) is { } refusal)
        {
            return (int)refusal;
        }

        if (target.Def.GatherType == WorldObjectDef.Energy)
        {
            var rewards = ctx.Services.GetRequiredService<RewardService>();
            var energyCap = ctx.Services.GetRequiredService<GatherRewardService>().EnergyCap(player);
            if (await rewards.BalanceAsync(player.CharacterId, MoneyId.Energy) >= energyCap)
            {
                return (int)PacketError.CastingUnableActionState;
            }
        }

        return 0;
    }

    /// <summary>Reserves one of the object's remaining uses for the caster; an error when they are all taken.</summary>
    private static int TryClaimUse(WorldObject target, long characterId, long now)
    {
        lock (target)
        {
            if (target.Casters.Count >= target.RemainingUses && !target.Casters.ContainsKey(characterId))
            {
                return (int)PacketError.CastingAlreadyHasCastingUser;
            }

            target.Casters[characterId] = now;
        }

        return 0;
    }

    private static void ReleaseUse(WorldObject target, long characterId)
    {
        lock (target)
        {
            target.Casters.Remove(characterId);
        }
    }

    private void ScheduleCompletion(Session session, long characterId, CastingState cast, Zone zone, WorldObject target, long endsAt)
    {
        _ = Task.Run(async () =>
        {
            var wait = endsAt - WorldObjectRegistry.NowMs;
            if (wait > 0)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(wait));
            }

            try
            {
                using var scope = scopes.CreateScope();
                var gather = scope.ServiceProvider.GetRequiredService<GatherService>();
                await gather.CompleteAsync(session, characterId, cast, zone, target, scope.ServiceProvider);
            }
            catch (Exception error)
            {
                log.LogWarning(error, "gather: completing cast of {Character} on {Object} failed", characterId, target.ObjectId);
            }
        });
    }

    private async Task SendCastEndAsync(PacketContext ctx, PlayerEntity player, CastingState cast, WorldObject target)
    {
        await ctx.SendAsync(PacketType.GameClientCastingSuccess, new _packet_s_casting_success
        {
            Uid = (ulong)player.CharacterId,
            CastingType = cast.Type,
            CastingTargetUid = target.Uid,
            CastingSuccessValue = 1,
            IsAutoCasting = cast.Auto,
            CastingSubType = (int)cast.SubType,
        });

        var end = new GAME_CLIENT_END_CASTING
        {
            CastingUserUid = (ulong)player.CharacterId,
            CastingType = cast.Type,
            IsAutoCasting = cast.Auto,
        };
        await ctx.SendAsync(PacketType.GameClientEndCasting, end);
        await world.BroadcastAsync(player, PacketType.GameClientEndCasting, end);
    }

    private static async Task SendRewardAsync(PacketContext ctx, long characterId, WorldObject target, RewardBag bag)
    {
        var reward = new _packet_game_client_activate_object_reward
        {
            ActivateUserUid = (ulong)characterId,
            ActivatedObjectUid = target.Uid,
        };
        reward.RewardCostInfo.AddRange(bag.GrantedCostBalances);
        reward.RewardItem.AddRange(bag.ItemViews);

        await ctx.SendAsync(PacketType.GameClientActivateObjectReward, reward);
        await RewardPush.SendAsync(ctx, bag);
    }

    /// <summary>Object state for everyone who sees it (and the gatherer).</summary>
    private static async Task SendObjectStateAsync(Zone zone, PlayerEntity player, WorldObject target, bool depleted)
    {
        var watchers = AoiVisibility.Watchers(zone, AoiKey.Of(target));
        if (!watchers.Contains(player))
        {
            watchers.Add(player);
        }

        var useCount = new GAME_CLIENT_OBJECT_UPDATE_USE_COUNT
        {
            ObjectUid = target.Uid,
            RemainingUseCount = (uint)target.RemainingUses,
        };
        await SendManyAsync(watchers, PacketType.GameClientObjectUpdateUseCount, useCount);

        if (depleted)
        {
            var state = new GAME_CLIENT_CHANGE_OBJECT_STATE { ObjectUid = target.Uid, ObjectState = target.State };
            await SendManyAsync(watchers, PacketType.GameClientChangeObjectState, state);

            // Hidden until the respawn tick brings it back.
            await AoiVisibility.RefreshEntityAsync(zone, target);
        }
    }

    private static async Task FailAsync(Session session, long characterId, int castingType, ulong targetUid, int reason)
    {
        var fail = new _packet_s_casting_fail
        {
            CastingUserUid = (ulong)characterId,
            FailReason = reason,
            CastingType = castingType,
            CastingTargetUid = targetUid,
        };

        try
        {
            await session.SendAsync((ushort)PacketType.GameClientCastingFail, fail.ToByteArray());
        }
        catch
        {
            // The session is gone; nothing to tell.
        }
    }

    private static async Task SendManyAsync(IEnumerable<PlayerEntity> recipients, PacketType id, IMessage message)
    {
        var body = message.ToByteArray();

        foreach (var recipient in recipients)
        {
            try
            {
                await recipient.Session.SendAsync((ushort)id, body);
            }
            catch
            {
                // The peer went away; the others still get it.
            }
        }
    }
}
