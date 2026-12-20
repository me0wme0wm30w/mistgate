using System.Text.RegularExpressions;
using Mistgate.GameData;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>
/// One MONSTER_FSM row: per state, the event -> next state transitions, parsed from entries like
/// ("EventTarget / Struck / Trace ","EventTarget / InAttackRange / Battle"). "Awake" means "wake up" = Idle.
/// Events without a transition in the current state are ignored, as in the table.
/// </summary>
public sealed partial class MonsterFsm
{
    private static readonly (string Column, FsmState State)[] Columns =
    [
        ("OnSleep", FsmState.Sleep),
        ("OnIdle", FsmState.Idle),
        ("OnPatrol", FsmState.Patrol),
        ("OnBattle", FsmState.Battle),
        ("OnTrace", FsmState.Trace),
        ("OnRunAway", FsmState.RunAway),
        ("OnComeBack", FsmState.ComeBack),
        ("OnAction", FsmState.Action),
        ("OnDead", FsmState.Dead),
    ];

    private readonly Dictionary<(FsmState, FsmEvent), FsmState> _next = new();

    public int Id { get; }

    private MonsterFsm(int id) => Id = id;

    public FsmState? Next(FsmState state, FsmEvent fsmEvent) =>
        _next.TryGetValue((state, fsmEvent), out var next) ? next : null;

    public bool Handles(FsmState state, FsmEvent fsmEvent) => _next.ContainsKey((state, fsmEvent));

    public static MonsterFsm Parse(CsvRow row)
    {
        var fsm = new MonsterFsm(row.Int("UniqueID"));

        foreach (var (column, state) in Columns)
        {
            foreach (Match match in EntryRegex().Matches(row[column]))
            {
                if (!Enum.TryParse<FsmEvent>(match.Groups[1].Value.Trim(), true, out var fsmEvent))
                {
                    continue;
                }

                if (ParseState(match.Groups[2].Value) is { } next)
                {
                    fsm._next[(state, fsmEvent)] = next;
                }
            }
        }

        return fsm;
    }

    /// <summary>The usual field-monster behaviour (passive, fights back when struck).</summary>
    public static MonsterFsm Default()
    {
        var fsm = new MonsterFsm(0);

        fsm._next[(FsmState.Sleep, FsmEvent.Struck)] = FsmState.Idle;
        fsm._next[(FsmState.Idle, FsmEvent.Struck)] = FsmState.Trace;
        fsm._next[(FsmState.Idle, FsmEvent.InAttackRange)] = FsmState.Battle;
        fsm._next[(FsmState.Patrol, FsmEvent.Struck)] = FsmState.Trace;
        fsm._next[(FsmState.Patrol, FsmEvent.InAttackRange)] = FsmState.Battle;
        fsm._next[(FsmState.Battle, FsmEvent.OutOfAttackRange)] = FsmState.Trace;
        fsm._next[(FsmState.Battle, FsmEvent.OutOfRegion)] = FsmState.ComeBack;
        fsm._next[(FsmState.Battle, FsmEvent.TargetEmpty)] = FsmState.ComeBack;
        fsm._next[(FsmState.Trace, FsmEvent.InAttackRange)] = FsmState.Battle;
        fsm._next[(FsmState.Trace, FsmEvent.OutOfRegion)] = FsmState.ComeBack;
        fsm._next[(FsmState.Trace, FsmEvent.TargetEmpty)] = FsmState.ComeBack;
        fsm._next[(FsmState.ComeBack, FsmEvent.ArriveRegion)] = FsmState.Idle;

        return fsm;
    }

    private static FsmState? ParseState(string text)
    {
        var name = text.Trim().TrimEnd('/').Trim();
        if (name.Equals("Awake", StringComparison.OrdinalIgnoreCase))
        {
            return FsmState.Idle;
        }

        return Enum.TryParse<FsmState>(name, true, out var state) ? state : null;
    }

    [GeneratedRegex(@"EventTarget\s*/\s*(\w+)\s*/\s*(\w+)")]
    private static partial Regex EntryRegex();
}
