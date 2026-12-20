using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Game.Guilds.Coop;
using Mistgate.Server.Tests.Infrastructure;

namespace Mistgate.Server.Tests.Guilds;

/// <summary>Guilds for guild tests: a guild with one member whose coop development node is at a given level.</summary>
public static class GuildFixtures
{
    /// <summary>A new character in a new guild; returns the character and guild ids.</summary>
    public static async Task<(long CharacterId, long GuildId)> MemberAsync(
        TestServer server,
        int grade = GuildService.GradeMaster,
        int? developLevel = null,
        int joinedHoursAgo = 48)
    {
        var characterId = await server.CreateCharacterAsync(level: 60);
        var registry = server.Get<GuildCoopMissionRegistry>();

        var guildId = await server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = $"G{Random.Shared.Next(100000)}", MasterId = characterId };
            db.Set<Guild>().Add(guild);
            await db.SaveChangesAsync();

            db.Set<GuildMember>().Add(new GuildMember
            {
                CharacterId = characterId,
                GuildId = guild.Id,
                Grade = grade,
                JoinedAt = DateTime.UtcNow.AddHours(-joinedHoursAgo),
            });
            db.Set<GuildDevelop>().Add(new GuildDevelop
            {
                GuildId = guild.Id,
                DevId = registry.DevelopId,
                Level = developLevel ?? registry.DevelopLevel,
            });
            await db.SaveChangesAsync();

            return guild.Id;
        });

        return (characterId, guildId);
    }
}
