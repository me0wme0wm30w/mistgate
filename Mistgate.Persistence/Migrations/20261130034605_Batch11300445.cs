using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Mistgate.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Batch11300445 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "character_achievements",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    AchievementId = table.Column<int>(type: "INTEGER", nullable: false),
                    GroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    Grade = table.Column<int>(type: "INTEGER", nullable: false),
                    RewardCount = table.Column<int>(type: "INTEGER", nullable: false),
                    RewardedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_achievements", x => new { x.CharacterId, x.AchievementId });
                });

            migrationBuilder.CreateTable(
                name: "character_content_progress",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Key = table.Column<long>(type: "INTEGER", nullable: false),
                    Value = table.Column<long>(type: "INTEGER", nullable: false),
                    Value2 = table.Column<long>(type: "INTEGER", nullable: false),
                    Time = table.Column<long>(type: "INTEGER", nullable: false),
                    Data = table.Column<string>(type: "TEXT", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_content_progress", x => new { x.CharacterId, x.Kind, x.Key });
                });

            migrationBuilder.CreateTable(
                name: "character_costumes",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    CostumeId = table.Column<int>(type: "INTEGER", nullable: false),
                    PaletteGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    PaletteMainId = table.Column<int>(type: "INTEGER", nullable: false),
                    PaletteMainBrightness = table.Column<int>(type: "INTEGER", nullable: false),
                    PaletteSubId = table.Column<int>(type: "INTEGER", nullable: false),
                    PaletteSubBrightness = table.Column<int>(type: "INTEGER", nullable: false),
                    AcquiredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_costumes", x => new { x.CharacterId, x.CostumeId });
                });

            migrationBuilder.CreateTable(
                name: "character_death_penalties",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    PenaltyType = table.Column<int>(type: "INTEGER", nullable: false),
                    StageId = table.Column<int>(type: "INTEGER", nullable: false),
                    X = table.Column<float>(type: "REAL", nullable: false),
                    Y = table.Column<float>(type: "REAL", nullable: false),
                    Z = table.Column<float>(type: "REAL", nullable: false),
                    Exp = table.Column<long>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    Recovered = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_death_penalties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "character_force_bloods",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    ForceId = table.Column<int>(type: "INTEGER", nullable: false),
                    BloodSlotId = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_force_bloods", x => new { x.CharacterId, x.ForceId, x.BloodSlotId });
                });

            migrationBuilder.CreateTable(
                name: "character_forces",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    ForceId = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    UpgradeTime = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_forces", x => new { x.CharacterId, x.ForceId });
                });

            migrationBuilder.CreateTable(
                name: "character_friends",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    FriendId = table.Column<long>(type: "INTEGER", nullable: false),
                    Favorite = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_friends", x => new { x.CharacterId, x.FriendId });
                });

            migrationBuilder.CreateTable(
                name: "character_growth",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Key = table.Column<long>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    Exp = table.Column<long>(type: "INTEGER", nullable: false),
                    Grade = table.Column<int>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_growth", x => new { x.CharacterId, x.Kind, x.Key });
                });

            migrationBuilder.CreateTable(
                name: "character_item_collections",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    CollectionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Slot = table.Column<int>(type: "INTEGER", nullable: false),
                    ItemIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_item_collections", x => new { x.CharacterId, x.CollectionId, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_item_extra_options",
                columns: table => new
                {
                    ItemUid = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Slot = table.Column<int>(type: "INTEGER", nullable: false),
                    Value1 = table.Column<int>(type: "INTEGER", nullable: false),
                    Value2 = table.Column<int>(type: "INTEGER", nullable: false),
                    SubValues = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_item_extra_options", x => new { x.ItemUid, x.Kind, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_masteries",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    SlotIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    MasteryCount = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_masteries", x => new { x.CharacterId, x.SlotIndex });
                });

            migrationBuilder.CreateTable(
                name: "character_pending_rerolls",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    ItemUid = table.Column<long>(type: "INTEGER", nullable: false),
                    IsSpecial = table.Column<bool>(type: "INTEGER", nullable: false),
                    Payload = table.Column<string>(type: "TEXT", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_pending_rerolls", x => new { x.CharacterId, x.Kind });
                });

            migrationBuilder.CreateTable(
                name: "character_phases",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    PhaseClass = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_phases", x => new { x.CharacterId, x.PhaseClass });
                });

            migrationBuilder.CreateTable(
                name: "character_pk_history",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    OpponentId = table.Column<long>(type: "INTEGER", nullable: false),
                    OpponentName = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    OpponentClass = table.Column<int>(type: "INTEGER", nullable: false),
                    OpponentCombatPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    Won = table.Column<bool>(type: "INTEGER", nullable: false),
                    IsAggressor = table.Column<bool>(type: "INTEGER", nullable: false),
                    At = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_pk_history", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "character_play_data",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    PlayDataId = table.Column<int>(type: "INTEGER", nullable: false),
                    Count = table.Column<long>(type: "INTEGER", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_play_data", x => new { x.CharacterId, x.PlayDataId });
                });

            migrationBuilder.CreateTable(
                name: "character_profiles",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Profile = table.Column<string>(type: "TEXT", maxLength: 256, nullable: false),
                    CustomTitle = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    CustomTitleShow = table.Column<bool>(type: "INTEGER", nullable: false),
                    EndlessTitleId = table.Column<int>(type: "INTEGER", nullable: false),
                    EndlessTitleBg = table.Column<int>(type: "INTEGER", nullable: false),
                    PkMode = table.Column<int>(type: "INTEGER", nullable: false),
                    PkPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    DailyKillCount = table.Column<int>(type: "INTEGER", nullable: false),
                    DailyDeathCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CurrentDeckId = table.Column<int>(type: "INTEGER", nullable: false),
                    OriginClass = table.Column<int>(type: "INTEGER", nullable: false),
                    PhaseUpdatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    EnergyPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    AdsViewCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AdsViewPoint = table.Column<int>(type: "INTEGER", nullable: false),
                    AdsDay = table.Column<int>(type: "INTEGER", nullable: false),
                    CaptchaReauthLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    CaptchaNextAuthAt = table.Column<long>(type: "INTEGER", nullable: false),
                    LastServerChangeAt = table.Column<long>(type: "INTEGER", nullable: false),
                    LastRebirthAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_profiles", x => x.CharacterId);
                });

            migrationBuilder.CreateTable(
                name: "character_skill_decks",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    DeckId = table.Column<int>(type: "INTEGER", nullable: false),
                    SlotId = table.Column<int>(type: "INTEGER", nullable: false),
                    SkillId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_skill_decks", x => new { x.CharacterId, x.DeckId, x.SlotId });
                });

            migrationBuilder.CreateTable(
                name: "character_slot_bindings",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Owner = table.Column<long>(type: "INTEGER", nullable: false),
                    Slot = table.Column<int>(type: "INTEGER", nullable: false),
                    Value = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_slot_bindings", x => new { x.CharacterId, x.Kind, x.Owner, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_storage_items",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    ItemIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    StackCount = table.Column<int>(type: "INTEGER", nullable: false),
                    SmeltingLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    Durability = table.Column<int>(type: "INTEGER", nullable: false),
                    TranceStep = table.Column<int>(type: "INTEGER", nullable: false),
                    RefineStep = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    Exp = table.Column<int>(type: "INTEGER", nullable: false),
                    HoleCount = table.Column<int>(type: "INTEGER", nullable: false),
                    PeriodEndTime = table.Column<int>(type: "INTEGER", nullable: false),
                    AcquisitionPath = table.Column<int>(type: "INTEGER", nullable: false),
                    AcquisitionPathValue = table.Column<int>(type: "INTEGER", nullable: false),
                    Options = table.Column<string>(type: "TEXT", nullable: false),
                    StoredAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_storage_items", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "character_tutorials",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    TutorialGroupId = table.Column<int>(type: "INTEGER", nullable: false),
                    ClearedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_tutorials", x => new { x.CharacterId, x.TutorialGroupId });
                });

            migrationBuilder.CreateTable(
                name: "character_unsealing_slots",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Slot = table.Column<int>(type: "INTEGER", nullable: false),
                    ItemIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    StartTime = table.Column<long>(type: "INTEGER", nullable: false),
                    Duration = table.Column<int>(type: "INTEGER", nullable: false),
                    AccelerateSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    SupportCount = table.Column<int>(type: "INTEGER", nullable: false),
                    IsSupportable = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_unsealing_slots", x => new { x.CharacterId, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_waypoints",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    WaypointId = table.Column<int>(type: "INTEGER", nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_waypoints", x => new { x.CharacterId, x.WaypointId });
                });

            migrationBuilder.CreateTable(
                name: "chat_blocks",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    BlockedId = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_blocks", x => new { x.CharacterId, x.BlockedId });
                });

            migrationBuilder.CreateTable(
                name: "dominion_appointments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DominionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Tid = table.Column<int>(type: "INTEGER", nullable: false),
                    TargetId = table.Column<long>(type: "INTEGER", nullable: false),
                    TargetName = table.Column<string>(type: "TEXT", nullable: false),
                    WorldId = table.Column<int>(type: "INTEGER", nullable: false),
                    Value = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_appointments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "dominion_currencies",
                columns: table => new
                {
                    DominionId = table.Column<int>(type: "INTEGER", nullable: false),
                    CostType = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<long>(type: "INTEGER", nullable: false),
                    GivenToGuilds = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_currencies", x => new { x.DominionId, x.CostType });
                });

            migrationBuilder.CreateTable(
                name: "dominion_histories",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    DominionId = table.Column<int>(type: "INTEGER", nullable: false),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    HistoryType = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxRate = table.Column<int>(type: "INTEGER", nullable: false),
                    PrizeTid = table.Column<int>(type: "INTEGER", nullable: false),
                    TitleTid = table.Column<int>(type: "INTEGER", nullable: false),
                    WantedTid = table.Column<int>(type: "INTEGER", nullable: false),
                    ImperialOrderTid = table.Column<int>(type: "INTEGER", nullable: false),
                    SenderId = table.Column<long>(type: "INTEGER", nullable: false),
                    SenderName = table.Column<string>(type: "TEXT", nullable: false),
                    ReceiverId = table.Column<long>(type: "INTEGER", nullable: false),
                    ReceiverName = table.Column<string>(type: "TEXT", nullable: false),
                    CostType = table.Column<int>(type: "INTEGER", nullable: false),
                    CostValue = table.Column<long>(type: "INTEGER", nullable: false),
                    IsStorage = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_histories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "dominion_wanted",
                columns: table => new
                {
                    TargetCharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    DominionPkTid = table.Column<int>(type: "INTEGER", nullable: false),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    StartAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_wanted", x => x.TargetCharacterId);
                });

            migrationBuilder.CreateTable(
                name: "dominions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnerGuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    OccupiedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    TaxRate = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxRateNew = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxRateGold = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxRateNewGold = table.Column<int>(type: "INTEGER", nullable: false),
                    TaxRateUpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ImperialOrder = table.Column<int>(type: "INTEGER", nullable: false),
                    ImperialOrderEndAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                    ImperialOrderCount = table.Column<int>(type: "INTEGER", nullable: false),
                    CaptureMapColorId = table.Column<int>(type: "INTEGER", nullable: false),
                    Proclamation = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "friend_requests",
                columns: table => new
                {
                    SenderId = table.Column<long>(type: "INTEGER", nullable: false),
                    ReceiverId = table.Column<long>(type: "INTEGER", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_friend_requests", x => new { x.SenderId, x.ReceiverId });
                });

            migrationBuilder.CreateTable(
                name: "great_buildings",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    BuildingUid = table.Column<int>(type: "INTEGER", nullable: false),
                    Opened = table.Column<bool>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    UpgradeEndAt = table.Column<long>(type: "INTEGER", nullable: false),
                    LastHarvestTime = table.Column<long>(type: "INTEGER", nullable: false),
                    TreasureCount = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_great_buildings", x => new { x.CharacterId, x.BuildingUid });
                });

            migrationBuilder.CreateTable(
                name: "guild_currencies",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    CostType = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_currencies", x => new { x.GuildId, x.CostType });
                });

            migrationBuilder.CreateTable(
                name: "guild_develops",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    DevId = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    Exp = table.Column<int>(type: "INTEGER", nullable: false),
                    LevelupEndAt = table.Column<long>(type: "INTEGER", nullable: false),
                    LevelupMaxTime = table.Column<int>(type: "INTEGER", nullable: false),
                    SkillEndAt = table.Column<long>(type: "INTEGER", nullable: false),
                    SkillPoint = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_develops", x => new { x.GuildId, x.DevId });
                });

            migrationBuilder.CreateTable(
                name: "guild_donations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    CostType = table.Column<int>(type: "INTEGER", nullable: false),
                    Amount = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_donations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_gifts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    GiftId = table.Column<int>(type: "INTEGER", nullable: false),
                    TabType = table.Column<int>(type: "INTEGER", nullable: false),
                    SenderId = table.Column<long>(type: "INTEGER", nullable: false),
                    SenderName = table.Column<string>(type: "TEXT", nullable: false),
                    IsOpen = table.Column<bool>(type: "INTEGER", nullable: false),
                    GainType = table.Column<int>(type: "INTEGER", nullable: false),
                    GainSubType = table.Column<int>(type: "INTEGER", nullable: false),
                    GainValue = table.Column<int>(type: "INTEGER", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_gifts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_grade_names",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    Grade = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_grade_names", x => new { x.GuildId, x.Grade });
                });

            migrationBuilder.CreateTable(
                name: "guild_histories",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    HistoryIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    HistoryGroup = table.Column<int>(type: "INTEGER", nullable: false),
                    HistorySubGroup = table.Column<int>(type: "INTEGER", nullable: false),
                    MemberId = table.Column<long>(type: "INTEGER", nullable: false),
                    Text = table.Column<string>(type: "TEXT", nullable: false),
                    Num = table.Column<long>(type: "INTEGER", nullable: false),
                    CostType = table.Column<int>(type: "INTEGER", nullable: false),
                    CostValue = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_histories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_join_requests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    RequestedBy = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_join_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_members",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    Grade = table.Column<int>(type: "INTEGER", nullable: false),
                    CustomTitle = table.Column<string>(type: "TEXT", nullable: false),
                    PositionNum = table.Column<int>(type: "INTEGER", nullable: false),
                    PartnerMemberId = table.Column<long>(type: "INTEGER", nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Authorities = table.Column<string>(type: "TEXT", nullable: false),
                    CostGiveCount = table.Column<int>(type: "INTEGER", nullable: false),
                    LastSupplyAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_members", x => x.CharacterId);
                });

            migrationBuilder.CreateTable(
                name: "guild_options",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    OptionType = table.Column<int>(type: "INTEGER", nullable: false),
                    Value = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_options", x => new { x.GuildId, x.OptionType });
                });

            migrationBuilder.CreateTable(
                name: "guild_painting_trades",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    UserEventId = table.Column<int>(type: "INTEGER", nullable: false),
                    OwnerCharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    RegItemId = table.Column<int>(type: "INTEGER", nullable: false),
                    RegItemCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ExchangeItemId = table.Column<int>(type: "INTEGER", nullable: false),
                    ExchangeItemCount = table.Column<int>(type: "INTEGER", nullable: false),
                    Exchanged = table.Column<bool>(type: "INTEGER", nullable: false),
                    ExchangerCharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Complete = table.Column<bool>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_painting_trades", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_relations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    TargetGuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_relations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_tournament_entries",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    Num = table.Column<int>(type: "INTEGER", nullable: false),
                    AppliedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    Skills = table.Column<string>(type: "TEXT", nullable: false),
                    SkillPoint = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_tournament_entries", x => x.GuildId);
                });

            migrationBuilder.CreateTable(
                name: "guild_translations",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    ContentsIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    LanguageIdx = table.Column<int>(type: "INTEGER", nullable: false),
                    Text = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_translations", x => new { x.GuildId, x.ContentsIndex, x.LanguageIdx });
                });

            migrationBuilder.CreateTable(
                name: "guild_wanted",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    TargetCharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    Grade = table.Column<int>(type: "INTEGER", nullable: false),
                    KillCountLimit = table.Column<int>(type: "INTEGER", nullable: false),
                    KillCount = table.Column<int>(type: "INTEGER", nullable: false),
                    EndAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_wanted", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guilds",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    WorldId = table.Column<int>(type: "INTEGER", nullable: false),
                    Name = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    Mark = table.Column<int>(type: "INTEGER", nullable: false),
                    MarkEdge = table.Column<int>(type: "INTEGER", nullable: false),
                    JoinType = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    Exp = table.Column<long>(type: "INTEGER", nullable: false),
                    Pr = table.Column<string>(type: "TEXT", nullable: false),
                    Notice = table.Column<string>(type: "TEXT", nullable: false),
                    MasterId = table.Column<long>(type: "INTEGER", nullable: false),
                    MasterName = table.Column<string>(type: "TEXT", nullable: false),
                    JoinLimitCombatPoint = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    GiftLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    GiftExp = table.Column<int>(type: "INTEGER", nullable: false),
                    GiftBoxKey = table.Column<int>(type: "INTEGER", nullable: false),
                    LastBoxOpenTime = table.Column<long>(type: "INTEGER", nullable: false),
                    RecommendDevelopIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    Tendency = table.Column<int>(type: "INTEGER", nullable: false),
                    ShopState = table.Column<int>(type: "INTEGER", nullable: false),
                    ShopSellCostType = table.Column<int>(type: "INTEGER", nullable: false),
                    ShopSellCount = table.Column<int>(type: "INTEGER", nullable: false),
                    ShopSellRemain = table.Column<int>(type: "INTEGER", nullable: false),
                    ShopSellPrice = table.Column<int>(type: "INTEGER", nullable: false),
                    ShopIncome = table.Column<long>(type: "INTEGER", nullable: false),
                    ShopEndTime = table.Column<long>(type: "INTEGER", nullable: false),
                    CommandMarkIdx = table.Column<int>(type: "INTEGER", nullable: false),
                    CommandMarkTargetId = table.Column<long>(type: "INTEGER", nullable: false),
                    CommandMarkTargetName = table.Column<string>(type: "TEXT", nullable: false),
                    ExpeditionTickets = table.Column<int>(type: "INTEGER", nullable: false),
                    ExpeditionTicketDate = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guilds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "hall_of_hero_votes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    VoterId = table.Column<long>(type: "INTEGER", nullable: false),
                    TargetId = table.Column<long>(type: "INTEGER", nullable: false),
                    Day = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hall_of_hero_votes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "mails",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ReceiverId = table.Column<long>(type: "INTEGER", nullable: false),
                    SenderId = table.Column<long>(type: "INTEGER", nullable: true),
                    SenderName = table.Column<string>(type: "TEXT", nullable: false),
                    ReceiverName = table.Column<string>(type: "TEXT", nullable: false),
                    MailType = table.Column<int>(type: "INTEGER", nullable: false),
                    Title = table.Column<string>(type: "TEXT", nullable: false),
                    SubTitle = table.Column<string>(type: "TEXT", nullable: false),
                    Contents = table.Column<string>(type: "TEXT", nullable: false),
                    TitleIdx = table.Column<int>(type: "INTEGER", nullable: false),
                    SubTitleIdx = table.Column<int>(type: "INTEGER", nullable: false),
                    ContentsIdx = table.Column<int>(type: "INTEGER", nullable: false),
                    SentAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    IsRead = table.Column<bool>(type: "INTEGER", nullable: false),
                    GiftReceived = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mails", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "pk_wanted",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    RegistrantId = table.Column<long>(type: "INTEGER", nullable: false),
                    TargetId = table.Column<long>(type: "INTEGER", nullable: false),
                    PrizeType = table.Column<int>(type: "INTEGER", nullable: false),
                    Prize = table.Column<long>(type: "INTEGER", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pk_wanted", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ranking_reward_claims",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "INTEGER", nullable: false),
                    RankingType = table.Column<int>(type: "INTEGER", nullable: false),
                    Day = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ranking_reward_claims", x => new { x.CharacterId, x.RankingType, x.Day });
                });

            migrationBuilder.CreateTable(
                name: "siege_bids",
                columns: table => new
                {
                    SiegeTid = table.Column<int>(type: "INTEGER", nullable: false),
                    GuildId = table.Column<long>(type: "INTEGER", nullable: false),
                    Value = table.Column<long>(type: "INTEGER", nullable: false),
                    BidAt = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_siege_bids", x => new { x.SiegeTid, x.GuildId });
                });

            migrationBuilder.CreateTable(
                name: "trade_listings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SellerId = table.Column<long>(type: "INTEGER", nullable: false),
                    BuyerId = table.Column<long>(type: "INTEGER", nullable: true),
                    ItemUid = table.Column<long>(type: "INTEGER", nullable: false),
                    ItemIndex = table.Column<int>(type: "INTEGER", nullable: false),
                    StackCount = table.Column<int>(type: "INTEGER", nullable: false),
                    SmeltingLevel = table.Column<int>(type: "INTEGER", nullable: false),
                    Durability = table.Column<int>(type: "INTEGER", nullable: false),
                    TranceStep = table.Column<int>(type: "INTEGER", nullable: false),
                    RefineStep = table.Column<int>(type: "INTEGER", nullable: false),
                    Level = table.Column<int>(type: "INTEGER", nullable: false),
                    Exp = table.Column<int>(type: "INTEGER", nullable: false),
                    HoleCount = table.Column<int>(type: "INTEGER", nullable: false),
                    AcquisitionPath = table.Column<int>(type: "INTEGER", nullable: false),
                    AcquisitionPathValue = table.Column<int>(type: "INTEGER", nullable: false),
                    Options = table.Column<string>(type: "TEXT", nullable: false),
                    CostType = table.Column<int>(type: "INTEGER", nullable: false),
                    Price = table.Column<long>(type: "INTEGER", nullable: false),
                    State = table.Column<int>(type: "INTEGER", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    SoldAt = table.Column<DateTime>(type: "TEXT", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trade_listings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "whisper_messages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    SenderId = table.Column<long>(type: "INTEGER", nullable: false),
                    ReceiverId = table.Column<long>(type: "INTEGER", nullable: false),
                    Message = table.Column<string>(type: "TEXT", maxLength: 512, nullable: false),
                    SentAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                    HiddenForSender = table.Column<bool>(type: "INTEGER", nullable: false),
                    HiddenForReceiver = table.Column<bool>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_whisper_messages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "mail_attachments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    MailId = table.Column<long>(type: "INTEGER", nullable: false),
                    Kind = table.Column<int>(type: "INTEGER", nullable: false),
                    Index = table.Column<int>(type: "INTEGER", nullable: false),
                    Count = table.Column<long>(type: "INTEGER", nullable: false),
                    SmeltingLevel = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mail_attachments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_mail_attachments_mails_MailId",
                        column: x => x.MailId,
                        principalTable: "mails",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_character_death_penalties_CharacterId",
                table: "character_death_penalties",
                column: "CharacterId");

            migrationBuilder.CreateIndex(
                name: "IX_character_friends_FriendId",
                table: "character_friends",
                column: "FriendId");

            migrationBuilder.CreateIndex(
                name: "IX_character_pk_history_CharacterId_At",
                table: "character_pk_history",
                columns: new[] { "CharacterId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_character_storage_items_CharacterId_Kind_ItemIndex",
                table: "character_storage_items",
                columns: new[] { "CharacterId", "Kind", "ItemIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_chat_blocks_BlockedId",
                table: "chat_blocks",
                column: "BlockedId");

            migrationBuilder.CreateIndex(
                name: "IX_dominion_appointments_DominionId_Kind_Tid",
                table: "dominion_appointments",
                columns: new[] { "DominionId", "Kind", "Tid" });

            migrationBuilder.CreateIndex(
                name: "IX_dominion_histories_DominionId_IsStorage",
                table: "dominion_histories",
                columns: new[] { "DominionId", "IsStorage" });

            migrationBuilder.CreateIndex(
                name: "IX_dominions_OwnerGuildId",
                table: "dominions",
                column: "OwnerGuildId");

            migrationBuilder.CreateIndex(
                name: "IX_friend_requests_ReceiverId",
                table: "friend_requests",
                column: "ReceiverId");

            migrationBuilder.CreateIndex(
                name: "IX_guild_donations_GuildId_CharacterId",
                table: "guild_donations",
                columns: new[] { "GuildId", "CharacterId" });

            migrationBuilder.CreateIndex(
                name: "IX_guild_gifts_CharacterId_TabType",
                table: "guild_gifts",
                columns: new[] { "CharacterId", "TabType" });

            migrationBuilder.CreateIndex(
                name: "IX_guild_histories_GuildId_HistoryGroup",
                table: "guild_histories",
                columns: new[] { "GuildId", "HistoryGroup" });

            migrationBuilder.CreateIndex(
                name: "IX_guild_join_requests_CharacterId",
                table: "guild_join_requests",
                column: "CharacterId");

            migrationBuilder.CreateIndex(
                name: "IX_guild_join_requests_GuildId_CharacterId_Kind",
                table: "guild_join_requests",
                columns: new[] { "GuildId", "CharacterId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_guild_members_GuildId",
                table: "guild_members",
                column: "GuildId");

            migrationBuilder.CreateIndex(
                name: "IX_guild_painting_trades_GuildId_UserEventId",
                table: "guild_painting_trades",
                columns: new[] { "GuildId", "UserEventId" });

            migrationBuilder.CreateIndex(
                name: "IX_guild_relations_GuildId_TargetGuildId_Kind",
                table: "guild_relations",
                columns: new[] { "GuildId", "TargetGuildId", "Kind" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_guild_relations_TargetGuildId",
                table: "guild_relations",
                column: "TargetGuildId");

            migrationBuilder.CreateIndex(
                name: "IX_guild_wanted_GuildId_TargetCharacterId",
                table: "guild_wanted",
                columns: new[] { "GuildId", "TargetCharacterId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_guilds_Name",
                table: "guilds",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_hall_of_hero_votes_TargetId",
                table: "hall_of_hero_votes",
                column: "TargetId");

            migrationBuilder.CreateIndex(
                name: "IX_hall_of_hero_votes_VoterId_Day",
                table: "hall_of_hero_votes",
                columns: new[] { "VoterId", "Day" });

            migrationBuilder.CreateIndex(
                name: "IX_mail_attachments_MailId",
                table: "mail_attachments",
                column: "MailId");

            migrationBuilder.CreateIndex(
                name: "IX_mails_ReceiverId_SentAt",
                table: "mails",
                columns: new[] { "ReceiverId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_pk_wanted_TargetId",
                table: "pk_wanted",
                column: "TargetId");

            migrationBuilder.CreateIndex(
                name: "IX_trade_listings_BuyerId",
                table: "trade_listings",
                column: "BuyerId");

            migrationBuilder.CreateIndex(
                name: "IX_trade_listings_SellerId",
                table: "trade_listings",
                column: "SellerId");

            migrationBuilder.CreateIndex(
                name: "IX_trade_listings_State_ItemIndex",
                table: "trade_listings",
                columns: new[] { "State", "ItemIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_whisper_messages_ReceiverId_SentAt",
                table: "whisper_messages",
                columns: new[] { "ReceiverId", "SentAt" });

            migrationBuilder.CreateIndex(
                name: "IX_whisper_messages_SenderId_ReceiverId_SentAt",
                table: "whisper_messages",
                columns: new[] { "SenderId", "ReceiverId", "SentAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "character_achievements");

            migrationBuilder.DropTable(
                name: "character_content_progress");

            migrationBuilder.DropTable(
                name: "character_costumes");

            migrationBuilder.DropTable(
                name: "character_death_penalties");

            migrationBuilder.DropTable(
                name: "character_force_bloods");

            migrationBuilder.DropTable(
                name: "character_forces");

            migrationBuilder.DropTable(
                name: "character_friends");

            migrationBuilder.DropTable(
                name: "character_growth");

            migrationBuilder.DropTable(
                name: "character_item_collections");

            migrationBuilder.DropTable(
                name: "character_item_extra_options");

            migrationBuilder.DropTable(
                name: "character_masteries");

            migrationBuilder.DropTable(
                name: "character_pending_rerolls");

            migrationBuilder.DropTable(
                name: "character_phases");

            migrationBuilder.DropTable(
                name: "character_pk_history");

            migrationBuilder.DropTable(
                name: "character_play_data");

            migrationBuilder.DropTable(
                name: "character_profiles");

            migrationBuilder.DropTable(
                name: "character_skill_decks");

            migrationBuilder.DropTable(
                name: "character_slot_bindings");

            migrationBuilder.DropTable(
                name: "character_storage_items");

            migrationBuilder.DropTable(
                name: "character_tutorials");

            migrationBuilder.DropTable(
                name: "character_unsealing_slots");

            migrationBuilder.DropTable(
                name: "character_waypoints");

            migrationBuilder.DropTable(
                name: "chat_blocks");

            migrationBuilder.DropTable(
                name: "dominion_appointments");

            migrationBuilder.DropTable(
                name: "dominion_currencies");

            migrationBuilder.DropTable(
                name: "dominion_histories");

            migrationBuilder.DropTable(
                name: "dominion_wanted");

            migrationBuilder.DropTable(
                name: "dominions");

            migrationBuilder.DropTable(
                name: "friend_requests");

            migrationBuilder.DropTable(
                name: "great_buildings");

            migrationBuilder.DropTable(
                name: "guild_currencies");

            migrationBuilder.DropTable(
                name: "guild_develops");

            migrationBuilder.DropTable(
                name: "guild_donations");

            migrationBuilder.DropTable(
                name: "guild_gifts");

            migrationBuilder.DropTable(
                name: "guild_grade_names");

            migrationBuilder.DropTable(
                name: "guild_histories");

            migrationBuilder.DropTable(
                name: "guild_join_requests");

            migrationBuilder.DropTable(
                name: "guild_members");

            migrationBuilder.DropTable(
                name: "guild_options");

            migrationBuilder.DropTable(
                name: "guild_painting_trades");

            migrationBuilder.DropTable(
                name: "guild_relations");

            migrationBuilder.DropTable(
                name: "guild_tournament_entries");

            migrationBuilder.DropTable(
                name: "guild_translations");

            migrationBuilder.DropTable(
                name: "guild_wanted");

            migrationBuilder.DropTable(
                name: "guilds");

            migrationBuilder.DropTable(
                name: "hall_of_hero_votes");

            migrationBuilder.DropTable(
                name: "mail_attachments");

            migrationBuilder.DropTable(
                name: "pk_wanted");

            migrationBuilder.DropTable(
                name: "ranking_reward_claims");

            migrationBuilder.DropTable(
                name: "siege_bids");

            migrationBuilder.DropTable(
                name: "trade_listings");

            migrationBuilder.DropTable(
                name: "whisper_messages");

            migrationBuilder.DropTable(
                name: "mails");
        }
    }
}
