using System.Collections.Concurrent;
using Mistgate.GameData;

namespace Mistgate.Game.Combat.Monsters;

/// <summary>MONSTER_FSM rows by UniqueID (= MONSTER.FSMIndex), parsed once.</summary>
public sealed class MonsterFsmRegistry(GameTables data)
{
    private readonly ConcurrentDictionary<int, MonsterFsm> _fsms = new();
    private readonly MonsterFsm _default = MonsterFsm.Default();

    public MonsterFsm For(int fsmIndex)
    {
        if (fsmIndex <= 0)
        {
            return _default;
        }

        return _fsms.GetOrAdd(fsmIndex, Load);
    }

    private MonsterFsm Load(int fsmIndex) =>
        data.Table("MONSTER_FSM").Find("UniqueID", fsmIndex) is { } row ? MonsterFsm.Parse(row) : _default;
}
