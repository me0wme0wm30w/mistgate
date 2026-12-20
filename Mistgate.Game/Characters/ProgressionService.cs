using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Google.Protobuf;
using Mistgate.Config;
using Mistgate.Domain.Characters;
using Mistgate.Game.Achievements;
using Mistgate.Game.Mail;
using Mistgate.Game.Party;
using Mistgate.Game.Quests.Requests;
using Mistgate.Game.Stats;
using Mistgate.Game.World;
using Mistgate.Net;
using Mistgate.Net.Handling;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Characters;

/// <summary>
/// Character exp and levels. Exp is counted within the current level (LEVEL.ReqExp of the level = exp needed for the
/// next one); the cap is <see cref="LevelCapAsync"/>, where exp stops at ReqExp. Sends GAME_CLIENT_GAIN_EXP (the client adds the
/// delta), and on level up GAME_CLIENT_LEVEL_UP {uid, level, exp, hp} to the player and its observers (the client
/// plays the effect for other uids), then GAME_CLIENT_CHANGE_STAT with the new stats and HP/MP refilled. A level gained
/// may make request quests known.
/// </summary>
public sealed class ProgressionService(
    GameDbContext db,
    StatTableRegistry tables,
    CharacterStatsService stats,
    WorldService world,
    PlayDataService playData,
    ServerConfig config)
{
    /// <summary>
    /// Give <paramref name="exp"/> to a character, level it up as far as the exp table allows, save and notify.
    /// Works for any character in the world (the packets go to that character's session, not necessarily ctx's).
    /// Returns the character's level afterwards (0 when the character does not exist). <paramref name="boosterExp"/> is the part of
    /// <paramref name="exp"/> that came from the exp booster (shown by the client as _packet_s_gainexp.exp_booster_value).
    /// </summary>
    public async Task<int> AddExpAsync(PacketContext ctx, long characterId, long exp, long boosterExp = 0)
    {
        var character = db.Characters.Local.FirstOrDefault(row => row.Id == characterId)
            ?? await db.Characters.FirstOrDefaultAsync(row => row.Id == characterId && row.DeletedAt == null);
        if (character is null)
        {
            return 0;
        }

        if (exp <= 0)
        {
            return character.Level;
        }

        var levelBefore = character.Level;
        var gained = await ApplyExpAsync(character, exp);
        await db.SaveChangesAsync();

        var session = stats.SessionOf(ctx, characterId);
        if (session is not null && gained > 0)
        {
            var gain = new _packet_s_gainexp
            {
                Exp = gained,
                ExpBoosterValue = (int)Math.Clamp(boosterExp, 0, int.MaxValue),
            };
            await session.SendAsync((ushort)PacketType.GameClientGainExp, gain.ToByteArray());
        }

        if (character.Level == levelBefore)
        {
            return character.Level;
        }

        await OnLevelUpAsync(ctx, character, levelBefore, session);

        return character.Level;
    }

    /// <summary>Adds the exp and levels up as far as it reaches; at the cap exp stops at ReqExp. Returns the exp actually kept.</summary>
    private async Task<long> ApplyExpAsync(Character character, long exp)
    {
        var maxLevel = await LevelCapAsync(character);
        var gained = exp;

        character.Exp += exp;

        while (character.Level < maxLevel && character.Exp >= tables.RequiredExp(character.ClassId, character.Level))
        {
            character.Exp -= tables.RequiredExp(character.ClassId, character.Level);
            character.Level++;
        }

        if (character.Level >= maxLevel)
        {
            var capExp = tables.RequiredExp(character.ClassId, maxLevel);

            if (capExp != long.MaxValue && character.Exp > capExp)
            {
                gained -= character.Exp - capExp;
                character.Exp = capExp;
            }
        }

        return gained;
    }

    private async Task OnLevelUpAsync(PacketContext ctx, Character character, int levelBefore, Session? session)
    {
        ctx.Log.LogInformation("progression: {Name} reached level {Level}", character.Name, character.Level);

        await SendDeathPenaltyGuideAsync(ctx, character, levelBefore);
        await playData.RecordAsync(ctx, character.Id, PlayDataEvents.LevelReached(), character.Level);

        // Resolved from the request scope: the quest services depend on this one.
        await ctx.Services.GetRequiredService<RequestDiscoveryService>().DiscoverAsync(ctx, character.Id);

        var refreshed = await stats.RefreshAsync(character.Id, fillVitals: true);
        var levelUp = new GAME_CLIENT_LEVEL_UP
        {
            Uid = (ulong)character.Id,
            Level = character.Level,
            Exp = (ulong)Math.Max(0, character.Exp),
            Hp = refreshed?.MaxHp ?? character.Vitals.Hp,
        };

        if (session is not null)
        {
            await session.SendAsync((ushort)PacketType.GameClientLevelUp, levelUp.ToByteArray());
        }

        if (world.Find(character.Id) is { } player)
        {
            player.Level = character.Level;
            await world.BroadcastAsync(player, PacketType.GameClientLevelUp, levelUp);
        }

        // the refilled mana and the new maxima reach the bars with the stats
        await stats.PushAsync(ctx, character.Id, fillVitals: true);

        // the party frames of the other members show the new level
        if (world.Find(character.Id) is { } leveled)
        {
            await ctx.Services.GetRequiredService<PartyMemberNotifyRegistry>().InfoAsync(leveled);
        }
    }

    /// <summary>Crossing SYSTEM_DATA.DeathPenalty_GuideMailLv sends the death-penalty guide mail (DeathPenalty_GuideMailid).</summary>
    private async Task SendDeathPenaltyGuideAsync(PacketContext ctx, Character character, int levelBefore)
    {
        var system = tables.Data.Table("SYSTEM_DATA").Rows.FirstOrDefault();
        if (system is null)
        {
            return;
        }

        var guideLevel = system.Int("DeathPenalty_GuideMailLv");
        if (guideLevel <= 0 || levelBefore >= guideLevel || character.Level < guideLevel)
        {
            return;
        }

        var mail = ctx.Services.GetRequiredService<MailService>();
        await mail.SendPresetAsync(character.Id, system.Int("DeathPenalty_GuideMailid"));
    }

    /// <summary>
    /// Level cap: the world's operator-set cap (<see cref="ServerConfig.LevelCap"/>, like the official server-side cap
    /// releases), never above CLASS.MaxLevel. STATUS 104 AddMaxLevel only appears in guild tables (guild level cap).
    /// </summary>
    public Task<int> LevelCapAsync(Character character)
    {
        var classMax = tables.MaxLevel(character.ClassId);
        var cap = config.LevelCap > 0 ? Math.Min(config.LevelCap, classMax) : classMax;

        return Task.FromResult(cap);
    }

    /// <summary>Exp needed to finish <paramref name="level"/> for a class (LEVEL.ReqExp).</summary>
    public long RequiredExp(int classId, int level) => tables.RequiredExp(classId, level);
}
