namespace Mistgate.Game.Combat.Passives;

/// <summary>
/// What an "on use" passive can react to when its owner casts a skill: whether the skill is an Ultimate (it costs dragon
/// rage), the crowd control holding the caster (0 = none) and the caster's buffs.
/// </summary>
public sealed record SkillUseTrigger(bool Ultimate, int OwnControl, BuffPicture OwnBuffs);
