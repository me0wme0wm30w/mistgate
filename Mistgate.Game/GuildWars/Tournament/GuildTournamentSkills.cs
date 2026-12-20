using Mistgate.Protocol;

namespace Mistgate.Game.GuildWars.Tournament;

/// <summary>A guild's saved tournament skill setup as stored on GuildTournamentEntry.Skills ("skillTid:skillIndex;...").</summary>
public static class GuildTournamentSkills
{
    public static List<_guild_tournament_skill_info> Parse(string text)
    {
        var skills = new List<_guild_tournament_skill_info>();

        foreach (var entry in text.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = entry.Split(':');
            if (parts.Length == 2 && int.TryParse(parts[0], out var skillTid) && int.TryParse(parts[1], out var skillIndex))
            {
                skills.Add(new _guild_tournament_skill_info { GuildTournamentSkillTid = skillTid, SkillIndex = skillIndex });
            }
        }

        return skills;
    }

    public static string Format(IEnumerable<_guild_tournament_skill_info> list) =>
        string.Join(';', list.Select(skill => $"{skill.GuildTournamentSkillTid}:{skill.SkillIndex}"));
}
