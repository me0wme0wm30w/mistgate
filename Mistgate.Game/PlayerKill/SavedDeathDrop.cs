using Mistgate.Game.Objects;
using Mistgate.Game.Runtime;
using Mistgate.Protocol;

namespace Mistgate.Game.PlayerKill;

/// <summary>A death drop object still on the ground when the state was saved: where it lies and what it holds.</summary>
public sealed record SavedDeathDrop(ZoneRef Zone, int ObjectId, _vector3 Position, DeathDrop Drop);
