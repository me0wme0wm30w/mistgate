using Google.Protobuf;
using Mistgate.Domain.Characters;
using Mistgate.Net;
using Mistgate.Protocol;

namespace Mistgate.Game.World;

/// <summary>A player present in a zone: appearance snapshot + live movement state, bound to its connection.</summary>
public sealed class PlayerEntity : IWorldEntity
{
    public required Session Session { get; init; }
    public required long CharacterId { get; init; }
    public required long ZoneUid { get; set; }

    // appearance (snapshot at enter)
    public required string Name { get; init; }
    public int ClassId { get; init; }
    public int Level { get; set; }
    public int WeaponItemIndex { get; init; }
    public int CostumeId { get; init; }
    public int HairColorIndex { get; init; }
    public int ClothesColorIndex { get; init; }
    public IReadOnlyList<CustomizeEntry> Customization { get; init; } = [];
    public int Hp { get; set; }
    public int MaxHp { get; set; }
    public int CombatPoint { get; set; }

    private readonly Lock _hpLock = new();

    /// <summary>
    /// Takes up to <paramref name="damage"/> HP in one step, never below <paramref name="floorHp"/>; a player already at
    /// 0 HP takes nothing. Of blows landing together, only the one that brings the HP to 0 is the death.
    /// </summary>
    public PlayerHpLoss TakeDamage(long damage, int floorHp = 0)
    {
        lock (_hpLock)
        {
            if (Hp <= 0 || damage <= 0)
            {
                return default;
            }

            var spared = floorHp > 0 && damage >= Hp;
            var taken = Math.Min(damage, Math.Max(0, Hp - floorHp));
            Hp -= (int)taken;

            return new PlayerHpLoss(taken, Hp == 0, spared);
        }
    }

    /// <summary>
    /// Raises the HP by <paramref name="amount"/> up to the max HP (at least 1); a player at 0 HP stays down. Returns the
    /// HP after the heal.
    /// </summary>
    public int Heal(long amount)
    {
        lock (_hpLock)
        {
            if (Hp > 0 && amount > 0)
            {
                Hp = (int)Math.Min(Math.Max(1, MaxHp), Hp + amount);
            }

            return Hp;
        }
    }

    /// <summary>Sets the HP outright (revival, operator commands): the one HP write that may raise a player at 0 HP.</summary>
    public void SetHp(int hp)
    {
        lock (_hpLock)
        {
            Hp = Math.Max(0, hp);
        }
    }

    /// <summary>Lowers the HP to <paramref name="maxHp"/> when it is above it (the max HP went down).</summary>
    public void CapHp(int maxHp)
    {
        lock (_hpLock)
        {
            Hp = Math.Min(Hp, Math.Max(0, maxHp));
        }
    }

    /// <summary>Guild name plate shown over the player (null = no guild); kept current by FieldIdentityService.</summary>
    public _guild_name_ui_info? Guild { get; set; }

    /// <summary>Custom title others see ("" when the player hides it or has none).</summary>
    public string CustomTitle { get; set; } = "";

    public int EndlessTitleId { get; set; }
    public int EndlessTitleBg { get; set; }

    /// <summary>Home world of the character (shown to others as appear.world_id).</summary>
    public int WorldId { get; init; }

    /// <summary>World whose zones the player is in (differs from <see cref="WorldId"/> on an expedition / the Domination server).</summary>
    public int PlayWorldId { get; set; }

    /// <summary>STAGE id of the zone the player is in (set on zone enter; ZoneUid is not a stage id on other worlds / instances).</summary>
    public int StageId { get; set; }

    // movement state (from CLIENT_GAME_SYNC_USER / SYNC_STATE)
    public _vector3 Position { get; set; } = new();
    public _vector3 Direction { get; set; } = new();
    public _vector3 Destination { get; set; } = new();
    public float MoveSpeed { get; set; }
    public float Degree { get; set; }
    public int State { get; set; }
    public int AnimState { get; set; }
    public int HeightState { get; set; }
    public int ActionState { get; set; }
    public int BattleState { get; set; }

    /// <summary>PK grade (PK_GRADE.PkGradeType) shown to others as the name colour; 2 = neutral.</summary>
    public int PkGrade { get; set; } = 2;

    /// <summary>End of the aggressor mark (pink name) shown to others; in the past = not marked.</summary>
    public DateTime AggressorUntil { get; set; }

    /// <summary>End of the latest bounty on the wanted list; in the past = not wanted.</summary>
    public DateTime WantedUntil { get; set; }

    /// <summary>When the player entered its current zone (its time there counts as time played when it leaves).</summary>
    public DateTime EnteredAt { get; init; } = DateTime.UtcNow;

    /// <summary>What other players receive when this one becomes visible.</summary>
    public _packet_s_appearUser ToAppear()
    {
        var appear = new _packet_s_appearUser
        {
            Uid = (ulong)CharacterId,
            ClassId = ClassId,
            Nickname = Name,
            Level = Level,
            Loc = Position,
            DestPos = Destination,
            Degree = Degree,
            MoveSpeed = MoveSpeed,
            Hp = Hp,
            MaxHp = MaxHp,
            WeaponId = WeaponItemIndex,
            CostumeId = CostumeId,
            HairColorIndexId = HairColorIndex,
            ClothesColorIndex = ClothesColorIndex,
            State = State,
            AnimState = AnimState,
            ActionState = ActionState,
            HeightState = HeightState,
            BattleState = BattleState,
            WorldId = (uint)WorldId,
            ZoneUid = (ulong)ZoneUid,
            CombatPoint = CombatPoint,
            GuildInfo = Guild?.Clone(),
            CustomTitle = CustomTitle,
            EndlessTitleId = EndlessTitleId,
            EndlessTitleBg = EndlessTitleBg,
            PkGrade = PkGrade,
            PkAssault = AggressorUntil > DateTime.UtcNow ? 1 : 0,
            IsWanted = WantedUntil > DateTime.UtcNow ? 1 : 0,
        };

        appear.CustomizeList.AddRange(Customization.Select(c => new customize_info { Type = c.Type, Value = c.Value }));

        var buffs = EntityBuffs.For(WorldService.EntityTypeUser, (ulong)CharacterId);
        appear.BuffList.AddRange(buffs);
        appear.SpecialEffectInfo.AddRange(buffs.SelectMany(b => b.BuffSpecialEffectInfo));

        return appear;
    }

    public _packet_s_syncUser ToSync() => new()
    {
        Uid = (ulong)CharacterId,
        Loc = Position,
        Direction = Direction,
        DestLoc = Destination,
        MoveSpeed = MoveSpeed,
        State = State,
        AnimState = AnimState,
        HeightState = HeightState,
        ActionState = ActionState,
        Degree = Degree,
        BattleState = BattleState,
        ZoneUid = (ulong)ZoneUid,
    };

    // ---- IWorldEntity (area of interest)

    public ulong Uid => (ulong)CharacterId;

    public int EntityType => WorldService.EntityTypeUser;

    public bool IsVisible => true;

    /// <summary>Dead Valley team (party_header_type) while the player fights in the valley; 0 elsewhere.</summary>
    public int DeadValleyTeam { get; set; }

    /// <summary>Dead Valley bead level the others see on the player (with <see cref="DeadValleyTeam"/>).</summary>
    public int DeadValleyBeadLevel { get; set; }

    /// <summary>How others see the player appear: with its team and bead level while it fights in the Dead Valley.</summary>
    public (PacketType Id, IMessage Msg) AppearPacket()
    {
        if (DeadValleyTeam <= 0)
        {
            return (PacketType.GameClientAppearUser, ToAppear());
        }

        var appear = new _packet_s_appearUser_dead_valley
        {
            PacketSAppearUser = ToAppear(),
            PartyHeaderType = DeadValleyTeam,
            BuffLv = DeadValleyBeadLevel,
        };

        return (PacketType.PacketSAppearUserDeadValley, appear);
    }

    public (PacketType Id, IMessage Msg) DisappearPacket(uint reason)
    {
        var disappear = new _packet_s_disappear_entity
        {
            Uid = Uid,
            EntityType = EntityType,
            DisappearReason = reason,
            ZoneUid = (ulong)ZoneUid,
        };

        return (PacketType.GameClientDisappearEntity, disappear);
    }
}
