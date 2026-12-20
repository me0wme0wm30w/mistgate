using Mistgate.Game;
using Mistgate.Game.Arena;
using Mistgate.Game.Characters;
using Mistgate.Game.DeadValley;
using Mistgate.Game.Party;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net.Handling;
using Mistgate.Protocol;

namespace Mistgate.Server.Handlers.Game.User;

/// <summary>
/// CLIENT_GAME_ONE_USER_REBIRTH {target_uid} -> GAME_CLIENT_ONE_USER_REBIRTH: revive another dead player standing in the
/// same zone (5 min cooldown); never yourself, never an enemy fighter of a Dead Valley battle, and never an Arena fighter
/// who fell in the running round (it stays down until the next round: "Cannot be used right now"). The target gets
/// GAME_CLIENT_BROADCAST_REVIVAL like a normal revival; in the Dead Valley reviving a teammate scores.
/// </summary>
[Packet(PacketType.ClientGameOneUserRebirth)]
public sealed class OneUserRebirthHandler(
    WorldService world,
    ProfileService profiles,
    VitalsService vitals,
    DeadValleyBattleRegistry deadValley,
    ArenaMatchRegistry arena,
    PartyMemberNotifyRegistry party,
    VitalsRegenRegistry regen)
    : PacketHandler<CLIENT_GAME_ONE_USER_REBIRTH>
{
    public const int CooldownSeconds = 300;

    public override async Task HandleAsync(PacketContext ctx, CLIENT_GAME_ONE_USER_REBIRTH req)
    {
        var reply = new GAME_CLIENT_ONE_USER_REBIRTH();
        var me = ctx.Session.CharacterId is { } characterId ? world.Find(characterId) : null;
        var target = world.Find((long)req.TargetUid);

        if (me is null)
        {
            reply.Result = (int)PacketError.CommonNotExistsCharacter;
        }
        else if (target is null || target == me || target.ZoneUid != me.ZoneUid)
        {
            reply.Result = (int)PacketError.CommonNotExistTargetUser;
        }
        else if (target.Hp > 0)
        {
            reply.Result = (int)PacketError.OneUserRebirthNotDeadTarget;
        }
        else if (deadValley.AreEnemies(me.CharacterId, target.CharacterId))
        {
            reply.Result = (int)PacketError.OneUserRebirthTargetIsEnemy;
        }
        else if (arena.HoldsDown(target.CharacterId))
        {
            reply.Result = (int)PacketError.CommonTryAgainInAFewMinutes;
        }
        else
        {
            await TryReviveAsync(me, target, reply);
        }

        await ctx.SendAsync(PacketType.GameClientOneUserRebirth, reply);
    }

    private async Task TryReviveAsync(PlayerEntity me, PlayerEntity target, GAME_CLIENT_ONE_USER_REBIRTH reply)
    {
        var profile = await profiles.GetAsync(me.CharacterId);
        var secondsLeft = profile.LastRebirthAt + CooldownSeconds - UnixTime.Now;

        if (secondsLeft > 0)
        {
            reply.Result = (int)PacketError.CommonTryAgainInAFewMinutes;
            reply.Cooltime = (int)secondsLeft;
            return;
        }

        profile.LastRebirthAt = UnixTime.Now;
        await profiles.SaveAsync();

        target.SetHp(target.MaxHp > 0 ? target.MaxHp : vitals.MaxHp(target.ClassId, target.Level));

        var revived = new _packet_s_revival
        {
            Uid = (ulong)target.CharacterId,
            EntityType = WorldService.EntityTypeUser,
            Hp = (uint)target.Hp,
            MaxHp = (uint)target.Hp,
        };
        await world.SendToAsync(target.CharacterId, PacketType.GameClientBroadcastRevival, revived);
        await world.BroadcastAsync(target, PacketType.GameClientBroadcastRevival, revived);

        // the revival alone leaves the revived player's bars on what they showed at death
        await regen.PushAsync(target);
        await party.AliveAsync(target, alive: true);

        reply.RemoteId = (int)target.CharacterId;
        reply.Cooltime = CooldownSeconds;

        // reviving a teammate in the Dead Valley scores
        await deadValley.OnRevivedAsync(me, target);
    }
}
