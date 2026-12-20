using System.Collections.Immutable;

namespace Mistgate.Game.Skills;

/// <summary>
/// The cast a character is playing: its skill, the step numbers already accepted (1 = the first), when the cast began and
/// when its last step was accepted. A later step or a chain is accepted only once per step number of this cast.
/// </summary>
public sealed record OpenCast(int SkillId, ImmutableHashSet<uint> Steps, DateTimeOffset StartedAt, DateTimeOffset LastStepAt);
