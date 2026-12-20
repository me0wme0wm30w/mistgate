using Mistgate.Game.Runtime;

namespace Mistgate.Game.Guilds.Coop;

/// <summary>A summoned coop boss as saved: its guild, mission group, zone, departure time and fight.</summary>
public sealed record SavedCoopBoss(long GuildId, int GroupId, ZoneRef Zone, DateTime LeavesAt, MonsterProgress Progress);
