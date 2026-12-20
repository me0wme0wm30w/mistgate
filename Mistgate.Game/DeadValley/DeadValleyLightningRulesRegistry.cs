using Mistgate.Game.Buffs;
using Mistgate.GameData;

namespace Mistgate.Game.DeadValley;

/// <summary>
/// The Great Lightning Circle of the valley, from the tables:
///  - the phases come at the DEAD_VALLEY_SETTING Call_DamageZoneImage*_Time moments (seconds of battle time left)
///    after the first one, which is the battle start with no damage area yet;
///  - each phase is announced by its "Transparent Monster" helper (<see cref="DeadValleyLightningPlan.Helpers"/>, whose
///    MONSTER_AI place-group action brings the circles when it is gone). The helper wears itself down with the buff of
///    its own attach-buff action (8) every second, so its MaxHP over that buff's flat damage is the warning time;
///  - the circles stand by <see cref="DeadValleyLightningPlan"/> around the outer boss rooms (the boss markers farthest
///    from the centre of all boss markers) and strike with their MONSTER normal attack.
/// </summary>
public sealed class DeadValleyLightningRulesRegistry(
    GameTables data,
    DeadValleyRulesRegistry rules,
    DeadValleyWaveRulesRegistry waveRules)
{
    private const int AttachBuffAction = 8, ActionSlots = 4;
    private const int MaxChainLength = 32;

    /// <summary>Boss markers at least this share of the farthest marker's distance from the centre are outer rooms.</summary>
    private const float OuterRoomShare = 0.75f;

    private IReadOnlyList<DeadValleyLightningPhase>? _phases;

    /// <summary>Where the phase helpers appear: the boss marker nearest the centre of all boss markers.</summary>
    public float[] HelperSpot
    {
        get
        {
            var (centreX, centreY, _) = Rooms();
            var nearest = waveRules.Bosses.MinBy(marker => Distance(marker.X - centreX, marker.Y - centreY));

            return nearest is null ? [centreX, centreY, 0] : [nearest.X, nearest.Y, nearest.Z];
        }
    }

    /// <summary>The phases, earliest first.</summary>
    public IReadOnlyList<DeadValleyLightningPhase> Phases => _phases ??= Load();

    private List<DeadValleyLightningPhase> Load()
    {
        var helpers = Helpers();
        var (centreX, centreY, rooms) = Rooms();

        return ImageTimes()
            .Skip(1)
            .Take(DeadValleyLightningPlan.Phases.Count)
            .Select((remaining, index) =>
            {
                var helper = index < helpers.Count ? helpers[index] : default;
                var strikers = rooms
                    .SelectMany(room => DeadValleyLightningPlan.Phases[index]
                        .Select(spot => Striker(spot, centreX, centreY, room.Angle, room.Z)))
                    .OfType<DeadValleyLightningStriker>()
                    .ToList();

                return new DeadValleyLightningPhase(remaining, helper.MonsterId, helper.BuffId, helper.Warning, strikers);
            })
            .ToList();
    }

    /// <summary>Call_DamageZoneImage1_Time, Call_DamageZoneImage2_Time... of the valley's setting, as far as they go.</summary>
    private List<int> ImageTimes()
    {
        var times = new List<int>();
        if (rules.Setting is not { } setting)
        {
            return times;
        }

        for (var image = 1; setting.Int($"Call_DamageZoneImage{image}_Time") is > 0 and var time; image++)
        {
            times.Add(time);
        }

        return times;
    }

    /// <summary>The helper of each phase with the buff of its attach-buff action and the seconds it lives.</summary>
    private List<(int MonsterId, int BuffId, int Warning)> Helpers()
    {
        return DeadValleyLightningPlan.Helpers
            .Select(monsterId =>
            {
                if (data.Table("MONSTER").Find("MonsterId", monsterId) is not { } monster)
                {
                    return (0, 0, 0);
                }

                var actions = Actions(monster.Int("AiIndex")).ToList();
                var buffId = actions.FirstOrDefault(action => action.Type == AttachBuffAction).Value;

                return (monsterId, buffId, Warning(monster, buffId));
            })
            .ToList();
    }

    /// <summary>The actions of a MONSTER_AI index: action type and first value of every used slot.</summary>
    private IEnumerable<(int Type, int Value)> Actions(int aiIndex)
    {
        if (aiIndex <= 0)
        {
            return [];
        }

        return data.Table("MONSTER_AI")
            .Where("AiIndex", aiIndex)
            .SelectMany(row => Enumerable.Range(1, ActionSlots)
                .Select(slot => (row.Int($"AiActionType_{slot}"), row.Int($"AiActionValue{slot}_1"))))
            .Where(action => action.Item1 > 0);
    }

    /// <summary>Seconds the helper lives: its MaxHP worn down by the flat damage of its own buff each second.</summary>
    private int Warning(CsvRow monster, int buffId)
    {
        var buff = buffId > 0 ? data.Table("BUFF").Find("BuffId", buffId) : null;
        var perSecond = buff is null
            ? 0
            : Enumerable.Range(1, 3)
                .Where(slot => buff.Int($"BuffIndex_{slot}") == BuffEffectId.DotFlat)
                .Sum(slot => buff.Long($"BuffValue_{slot}"));

        return perSecond <= 0 ? 0 : (int)Math.Ceiling(monster.Long("MaxHP") / (double)perSecond);
    }

    /// <summary>The centre of the boss markers and the direction (degrees) and height of every outer boss room.</summary>
    private (float X, float Y, List<(float Angle, float Z)> Rooms) Rooms()
    {
        var markers = waveRules.Bosses;
        if (markers.Count == 0)
        {
            return (0, 0, []);
        }

        var centreX = markers.Average(marker => marker.X);
        var centreY = markers.Average(marker => marker.Y);
        var farthest = markers.Max(marker => Distance(marker.X - centreX, marker.Y - centreY));

        var rooms = markers
            .Where(marker => Distance(marker.X - centreX, marker.Y - centreY) >= farthest * OuterRoomShare)
            .Select(marker => (Degrees(MathF.Atan2(marker.Y - centreY, marker.X - centreX)), marker.Z))
            .OrderBy(room => room.Item1)
            .ToList();

        return (centreX, centreY, rooms);
    }

    private DeadValleyLightningStriker? Striker(DeadValleyLightningSpot spot, float centreX, float centreY, float roomAngle, float z)
    {
        if (AttackOf(spot.MonsterId) is not { } attack)
        {
            return null;
        }

        var bearing = roomAngle + spot.Bearing;
        var radians = bearing * MathF.PI / 180f;
        var x = centreX + spot.Distance * MathF.Cos(radians);
        var y = centreY + spot.Distance * MathF.Sin(radians);

        return new DeadValleyLightningStriker(spot.MonsterId, x, y, z, Normalized(bearing + spot.Facing), attack);
    }

    /// <summary>The monster's normal attack with its chain (SKILL_ATTACK NextAttackLink).</summary>
    private DeadValleyLightningAttack? AttackOf(int monsterId)
    {
        var monster = data.Table("MONSTER").Find("MonsterId", monsterId);
        var attackId = BuffDataRegistry.Ints(monster?["MonNormalAttack"] ?? "").FirstOrDefault(id => id > 0);
        var attacks = data.Table("SKILL_ATTACK");
        if (attacks.Find("AttackId", attackId) is not { } first)
        {
            return null;
        }

        var chain = new List<int> { attackId };
        var link = first.Int("NextAttackLink");
        while (link > 0 && chain.Count < MaxChainLength && !chain.Contains(link) && attacks.Find("AttackId", link) is { } linked)
        {
            chain.Add(link);
            link = linked.Int("NextAttackLink");
        }

        var shape = first.Int("ImpactType") == (int)DeadValleyLightningShape.Strip
            ? DeadValleyLightningShape.Strip
            : DeadValleyLightningShape.Circle;

        return new DeadValleyLightningAttack(
            chain.ToArray(),
            shape,
            first.Float("AttackDistanceMax"),
            first.Float("AttackWidth"),
            BuffDataRegistry.Ints(first["Buff"]).Where(id => id > 0).ToArray());
    }

    private static float Distance(float dx, float dy) => MathF.Sqrt(dx * dx + dy * dy);

    private static float Degrees(float radians) => radians * 180f / MathF.PI;

    private static float Normalized(float degrees) => ((degrees % 360f) + 540f) % 360f - 180f;
}
