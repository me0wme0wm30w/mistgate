using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Characters;
using Mistgate.Domain.Force;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Guilds;
using Mistgate.Game.Items;
using Mistgate.Game.Ranking;
using Mistgate.Persistence;
using Mistgate.Protocol;

namespace Mistgate.Game.Characters;

/// <summary>
/// What other players see when they inspect a character (_other_user_ui_info): equipment, growth
/// (CharacterGrowthViewService), its guild (plate, grade, guild level, guild title, guild partner) and whether it is in
/// a join request with the viewer's guild.
/// </summary>
public sealed class CharacterViewService(
    GameDbContext db,
    CharacterService characters,
    ProfileService profiles,
    RankingService ranking,
    GuildService guilds,
    CharacterGrowthViewService growthViews)
{
    public async Task<WORLD_CLIENT_OTHER_CHARACTER_INFO> OtherInfoAsync(long targetId, long requesterId)
    {
        var response = new WORLD_CLIENT_OTHER_CHARACTER_INFO { RequestUid = (ulong)requesterId };

        var character = await characters.LoadFullAsync(targetId);
        if (character is null)
        {
            response.Result = (int)PacketError.CommonNotExistTargetUser;
            return response;
        }

        var profile = await profiles.FindAsync(targetId);
        var forces = await db.Set<CharacterForce>()
            .AsNoTracking()
            .Where(force => force.CharacterId == targetId)
            .ToListAsync();

        response.CharacterInfo = BuildInfo(character, profile, forces);
        await growthViews.FillAsync(response.CharacterInfo, targetId, character.Items);
        await AddGuildAsync(response, targetId, requesterId);
        response.RankInfo = new _other_user_ui_info_rank
        {
            PowerRanking = (uint)await ranking.PowerRankAsync(targetId),
            LevelRanking = (uint)await ranking.LevelRankAsync(targetId),
        };

        return response;
    }

    /// <summary>The target's guild and the join requests between it and the viewer's guild.</summary>
    private async Task AddGuildAsync(WORLD_CLIENT_OTHER_CHARACTER_INFO response, long targetId, long requesterId)
    {
        if (await guilds.MineAsync(targetId) is { } target)
        {
            response.CharacterInfo.GuildUid = (ulong)target.Guild.Id;
            response.GuildInfo = new _other_user_ui_info_guild
            {
                GuildNameInfo = GuildService.NameUi(target.Guild),
                GuildMemberGrade = target.Member.Grade,
                GuildLevel = target.Guild.Level,
                GuildCustomTitle = target.Member.CustomTitle,
            };
            response.GuildPartnerMemberUid = (ulong)target.Member.PartnerMemberId;
        }

        if (await guilds.MineAsync(requesterId) is not { } mine)
        {
            return;
        }

        var requests = await db.Set<GuildJoinRequest>()
            .AsNoTracking()
            .Where(request => request.GuildId == mine.Guild.Id && request.CharacterId == targetId)
            .Select(request => request.Kind)
            .ToListAsync();

        response.IsMyGuildApplicant = requests.Contains(GuildJoinRequestKind.Applicant);
        response.IsMyGuildInvite = requests.Contains(GuildJoinRequestKind.Invite);
    }

    private static _other_user_ui_info BuildInfo(Character character, CharacterProfile? profile, List<CharacterForce> forces)
    {
        var info = new _other_user_ui_info
        {
            UserUid = (ulong)character.Id,
            Nickname = character.Name,
            ClassIndex = character.ClassId,
            Level = character.Level,
            CombatPoint = character.CombatPoint,
            WorldId = (uint)character.WorldId,
            CurPlayWorldId = character.WorldId,
            CustomTitle = profile?.CustomTitle ?? "",
            IsCustomTitleShow = profile?.CustomTitleShow ?? false,
            Profile = profile?.Profile ?? "",
            PkPoint = profile?.AlignmentPoints ?? 0,
            EndlessTitleId = profile?.EndlessTitleId ?? 0,
            EndlessTitleBg = profile?.EndlessTitleBg ?? 0,
            SkillLevelCount = character.Skills.Sum(skill => skill.SkillLevel),
            ForceLevelCount = forces.Sum(force => force.Level),
        };

        var equipped = character.Items
            .Where(item => item.IsEquipped)
            .Select(item => new CharacterInfoEquipSlot { SlotIndex = item.EquipSlot ?? 0, Item = InventoryService.View(item) });
        info.EquipSlotList.AddRange(equipped);

        info.SkillList.AddRange(character.Skills.Select(skill => new _character_skill
        {
            SkillIndex = skill.SkillIndex,
            SkillLevel = skill.SkillLevel,
        }));
        info.ForceList.AddRange(forces.Select(force => new _force_level_info { ForceId = force.ForceId, Level = force.Level }));
        info.CustomizeList.AddRange(character.Customization.Select(part => new customize_info { Type = part.Type, Value = part.Value }));

        if (character.CostumeId > 0)
        {
            info.EquipCostumeList.Add(new _equip_costume_info { Parts = 1, CostumeIndex = character.CostumeId });
        }

        return info;
    }
}
