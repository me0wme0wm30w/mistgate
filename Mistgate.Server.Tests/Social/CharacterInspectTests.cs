using Microsoft.EntityFrameworkCore;
using Mistgate.Domain.Buildings;
using Mistgate.Domain.Growth;
using Mistgate.Domain.Guilds;
using Mistgate.Domain.Items;
using Mistgate.Domain.Mastery;
using Mistgate.Game.Characters;
using Mistgate.Game.Guilds;
using Mistgate.Protocol;
using Mistgate.Server.Tests.Infrastructure;
using Xunit;

namespace Mistgate.Server.Tests.Social;

/// <summary>Inspecting another character (CharacterViewService.OtherInfoAsync) shows its guild and growth.</summary>
public sealed class CharacterInspectTests : IAsyncLifetime
{
    private const int Building = 1000000;

    private TestServer _server = null!;

    public async Task InitializeAsync() => _server = await TestServer.StartAsync();

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private Task<Guild> AddGuildAsync(string name, long memberId, string memberTitle = "")
    {
        return _server.WithDbAsync(async db =>
        {
            var guild = new Guild { Name = name, Level = 4 };
            db.Set<Guild>().Add(guild);
            await db.SaveChangesAsync();

            db.Set<GuildMember>().Add(new GuildMember
            {
                CharacterId = memberId,
                GuildId = guild.Id,
                Grade = GuildService.GradeVice,
                CustomTitle = memberTitle,
            });
            await db.SaveChangesAsync();

            return guild;
        });
    }

    private async Task<WORLD_CLIENT_OTHER_CHARACTER_INFO> InspectAsync(long viewer, long target)
    {
        WORLD_CLIENT_OTHER_CHARACTER_INFO info = new();
        await _server.Connect(viewer).RunAsync<CharacterViewService>(async (views, _) =>
            info = await views.OtherInfoAsync(target, viewer));

        return info;
    }

    [GameDataFact]
    public async Task The_inspected_characters_guild_grade_and_title_are_shown()
    {
        var viewer = await _server.CreateCharacterAsync();
        var target = await _server.CreateCharacterAsync();
        var guild = await AddGuildAsync("Wolves", target, "Scout");

        var info = await InspectAsync(viewer, target);

        Assert.Equal((ulong)guild.Id, info.CharacterInfo.GuildUid);
        Assert.Equal("Wolves", info.GuildInfo.GuildNameInfo.GuildName);
        var guildInfo = info.GuildInfo;
        Assert.Equal((GuildService.GradeVice, 4, "Scout"), (guildInfo.GuildMemberGrade, guildInfo.GuildLevel, guildInfo.GuildCustomTitle));
    }

    [GameDataFact]
    public async Task Mastery_total_and_great_building_steps_are_shown()
    {
        var viewer = await _server.CreateCharacterAsync();
        var target = await _server.CreateCharacterAsync();
        await _server.WithDbAsync(async db =>
        {
            db.Set<CharacterMastery>().AddRange(
                new CharacterMastery { CharacterId = target, SlotIndex = 1, MasteryCount = 3 },
                new CharacterMastery { CharacterId = target, SlotIndex = 2, MasteryCount = 2 });
            db.Set<GreatBuilding>().Add(
                new GreatBuilding { CharacterId = target, BuildingUid = Building, Opened = true, Level = 6 });
            await db.SaveChangesAsync();
        });

        var info = await InspectAsync(viewer, target);

        Assert.Equal(5, info.CharacterInfo.MasteryLevelCount);
        var building = Assert.Single(info.CharacterInfo.GreatBuildingInfo);
        Assert.Equal(((uint)Building, 6), (building.BuildingId, building.Level));
    }

    [GameDataFact]
    public async Task An_application_to_the_viewers_guild_is_flagged()
    {
        var viewer = await _server.CreateCharacterAsync();
        var target = await _server.CreateCharacterAsync();
        var viewersGuild = await AddGuildAsync("Wolves", viewer);
        await _server.WithDbAsync(async db =>
        {
            db.Set<GuildJoinRequest>().Add(new GuildJoinRequest
            {
                GuildId = viewersGuild.Id,
                CharacterId = target,
                Kind = GuildJoinRequestKind.Applicant,
                RequestedBy = target,
            });
            await db.SaveChangesAsync();
        });

        var info = await InspectAsync(viewer, target);

        Assert.True(info.IsMyGuildApplicant);
        Assert.False(info.IsMyGuildInvite);
        Assert.Null(info.GuildInfo);
    }

    [GameDataFact]
    public async Task Pets_jewels_potential_and_holy_stuff_are_shown()
    {
        var viewer = await _server.CreateCharacterAsync();
        var target = await _server.CreateCharacterAsync();
        await _server.WithDbAsync(async db =>
        {
            var worn = new InventoryItem { CharacterId = target, ItemIndex = 200101001, IsEquipped = true, EquipSlot = 1 };
            var stored = new InventoryItem { CharacterId = target, ItemIndex = 200101001 };
            db.Set<InventoryItem>().AddRange(worn, stored);
            await db.SaveChangesAsync();

            db.Set<CharacterGrowth>().AddRange(
                Growth(target, GrowthKind.Pet, 11, grade: 3),
                Growth(target, GrowthKind.Pet, 12, grade: 1),
                Growth(target, GrowthKind.ActiveDeck, (int)BindingKind.PetDeck, level: 2),
                Growth(target, GrowthKind.Potential, 1, level: 4),
                Growth(target, GrowthKind.Potential, 2, level: 5),
                Growth(target, GrowthKind.Potential, 101, level: 2),
                Growth(target, GrowthKind.HolyStuff, 1001, grade: 2));
            db.Set<CharacterSlotBinding>().AddRange(
                Binding(target, BindingKind.PetDeck, owner: 2, slot: 1, value: 12),
                Binding(target, BindingKind.PetDeck, owner: 1, slot: 1, value: 11),
                Binding(target, BindingKind.PetEquip, owner: 12, slot: 3, value: 777),
                Binding(target, BindingKind.Jewel, owner: worn.Id, slot: 1, value: 1),
                Binding(target, BindingKind.Jewel, owner: worn.Id, slot: 2, value: 1),
                Binding(target, BindingKind.Jewel, owner: stored.Id, slot: 1, value: 1));
            await db.SaveChangesAsync();
        });

        var info = (await InspectAsync(viewer, target)).CharacterInfo;

        Assert.Equal([(11, 3), (12, 1)], info.PetList.Select(pet => (pet.Tid, pet.Grade)).ToList());
        var deckPet = Assert.Single(info.CurrPetInfoList);
        Assert.Equal((12, 1, 1), (deckPet.Tid, deckPet.Grade, deckPet.SlotId));
        Assert.Equal(777ul, Assert.Single(deckPet.EquipItemList).ItemUid);
        Assert.Equal(2, info.JewelCount);
        Assert.Equal([(1u, 9u), (2u, 2u)], info.PotentialLevelList.Select(node => (node.NodeCategory, node.TotalLevel)).ToList());
        var holy = Assert.Single(info.HolyStuffInfo);
        Assert.Equal((1u, 2u), (holy.PhaseGroupId, holy.Grade));
    }

    [GameDataFact]
    public async Task The_guild_partner_is_shown()
    {
        var viewer = await _server.CreateCharacterAsync();
        var target = await _server.CreateCharacterAsync();
        var guild = await AddGuildAsync("Wolves", target);
        await _server.WithDbAsync(async db =>
        {
            var member = await db.Set<GuildMember>().SingleAsync(row => row.CharacterId == target && row.GuildId == guild.Id);
            member.PartnerMemberId = viewer;
            await db.SaveChangesAsync();
        });

        var info = await InspectAsync(viewer, target);

        Assert.Equal((ulong)viewer, info.GuildPartnerMemberUid);
    }

    private static CharacterGrowth Growth(long characterId, GrowthKind kind, long key, int level = 0, int grade = 0) =>
        new() { CharacterId = characterId, Kind = kind, Key = key, Level = level, Grade = grade };

    private static CharacterSlotBinding Binding(long characterId, BindingKind kind, long owner, int slot, long value) =>
        new() { CharacterId = characterId, Kind = kind, Owner = owner, Slot = slot, Value = value };
}
