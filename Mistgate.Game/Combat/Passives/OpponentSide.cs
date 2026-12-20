using Mistgate.Game.World;
using Mistgate.Protocol;

namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// The other side of a fight as triggered passives see it: its buff key, its zone, whether it still lives and where it stands.
/// </summary>
public sealed record OpponentSide(AoiKey Key, long ZoneUid, Func<bool> Alive, _vector3 Position);
