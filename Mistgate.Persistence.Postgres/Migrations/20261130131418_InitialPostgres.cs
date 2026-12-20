using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Mistgate.Persistence.Postgres.Migrations
{
    /// <inheritdoc />
    public partial class InitialPostgres : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:NOCASE", "und-u-ks-level2,und-u-ks-level2,icu,False");

            migrationBuilder.CreateTable(
                name: "accounts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Login = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PlayerKey = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    LanguageCode = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    PushAgree = table.Column<bool>(type: "boolean", nullable: false),
                    NightPushAgree = table.Column<bool>(type: "boolean", nullable: false),
                    TermsAgreedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    BirthDate = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastLoginAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_accounts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "character_achievements",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    AchievementId = table.Column<int>(type: "integer", nullable: false),
                    GroupId = table.Column<int>(type: "integer", nullable: false),
                    Grade = table.Column<int>(type: "integer", nullable: false),
                    RewardCount = table.Column<int>(type: "integer", nullable: false),
                    RewardedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_achievements", x => new { x.CharacterId, x.AchievementId });
                });

            migrationBuilder.CreateTable(
                name: "character_buff",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    BuffId = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    StackCount = table.Column<int>(type: "integer", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    RemainingMs = table.Column<long>(type: "bigint", nullable: true),
                    OwnerType = table.Column<int>(type: "integer", nullable: false),
                    OwnerUid = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_buff", x => new { x.CharacterId, x.BuffId });
                });

            migrationBuilder.CreateTable(
                name: "character_content_progress",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Key = table.Column<long>(type: "bigint", nullable: false),
                    Value = table.Column<long>(type: "bigint", nullable: false),
                    Value2 = table.Column<long>(type: "bigint", nullable: false),
                    Time = table.Column<long>(type: "bigint", nullable: false),
                    Data = table.Column<string>(type: "text", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_content_progress", x => new { x.CharacterId, x.Kind, x.Key });
                });

            migrationBuilder.CreateTable(
                name: "character_costumes",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    CostumeId = table.Column<int>(type: "integer", nullable: false),
                    PaletteGroupId = table.Column<int>(type: "integer", nullable: false),
                    PaletteMainId = table.Column<int>(type: "integer", nullable: false),
                    PaletteMainBrightness = table.Column<int>(type: "integer", nullable: false),
                    PaletteSubId = table.Column<int>(type: "integer", nullable: false),
                    PaletteSubBrightness = table.Column<int>(type: "integer", nullable: false),
                    UpgradeLevel = table.Column<int>(type: "integer", nullable: false),
                    AcquiredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_costumes", x => new { x.CharacterId, x.CostumeId });
                });

            migrationBuilder.CreateTable(
                name: "character_death_penalties",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    PenaltyType = table.Column<int>(type: "integer", nullable: false),
                    StageId = table.Column<int>(type: "integer", nullable: false),
                    X = table.Column<float>(type: "real", nullable: false),
                    Y = table.Column<float>(type: "real", nullable: false),
                    Z = table.Column<float>(type: "real", nullable: false),
                    Exp = table.Column<long>(type: "bigint", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Recovered = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_death_penalties", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "character_force_bloods",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    ForceId = table.Column<int>(type: "integer", nullable: false),
                    BloodSlotId = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_force_bloods", x => new { x.CharacterId, x.ForceId, x.BloodSlotId });
                });

            migrationBuilder.CreateTable(
                name: "character_forces",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    ForceId = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    UpgradeTime = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_forces", x => new { x.CharacterId, x.ForceId });
                });

            migrationBuilder.CreateTable(
                name: "character_friends",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    FriendId = table.Column<long>(type: "bigint", nullable: false),
                    Favorite = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_friends", x => new { x.CharacterId, x.FriendId });
                });

            migrationBuilder.CreateTable(
                name: "character_growth",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Key = table.Column<long>(type: "bigint", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Exp = table.Column<long>(type: "bigint", nullable: false),
                    Grade = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_growth", x => new { x.CharacterId, x.Kind, x.Key });
                });

            migrationBuilder.CreateTable(
                name: "character_item_collections",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    CollectionId = table.Column<int>(type: "integer", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    ItemIndex = table.Column<int>(type: "integer", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_item_collections", x => new { x.CharacterId, x.CollectionId, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_item_extra_options",
                columns: table => new
                {
                    ItemUid = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    Value1 = table.Column<int>(type: "integer", nullable: false),
                    Value2 = table.Column<int>(type: "integer", nullable: false),
                    SubValues = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_item_extra_options", x => new { x.ItemUid, x.Kind, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_masteries",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    SlotIndex = table.Column<int>(type: "integer", nullable: false),
                    MasteryCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_masteries", x => new { x.CharacterId, x.SlotIndex });
                });

            migrationBuilder.CreateTable(
                name: "character_pending_rerolls",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    ItemUid = table.Column<long>(type: "bigint", nullable: false),
                    IsSpecial = table.Column<bool>(type: "boolean", nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_pending_rerolls", x => new { x.CharacterId, x.Kind });
                });

            migrationBuilder.CreateTable(
                name: "character_phases",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    PhaseClass = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_phases", x => new { x.CharacterId, x.PhaseClass });
                });

            migrationBuilder.CreateTable(
                name: "character_pk_history",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    OpponentId = table.Column<long>(type: "bigint", nullable: false),
                    OpponentName = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    OpponentClass = table.Column<int>(type: "integer", nullable: false),
                    OpponentCombatPoint = table.Column<int>(type: "integer", nullable: false),
                    Won = table.Column<bool>(type: "boolean", nullable: false),
                    IsAggressor = table.Column<bool>(type: "boolean", nullable: false),
                    At = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_pk_history", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "character_play_data",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    PlayDataId = table.Column<int>(type: "integer", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_play_data", x => new { x.CharacterId, x.PlayDataId });
                });

            migrationBuilder.CreateTable(
                name: "character_profiles",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Profile = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    CustomTitle = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    CustomTitleShow = table.Column<bool>(type: "boolean", nullable: false),
                    EndlessTitleId = table.Column<int>(type: "integer", nullable: false),
                    EndlessTitleBg = table.Column<int>(type: "integer", nullable: false),
                    PkMode = table.Column<int>(type: "integer", nullable: false),
                    PkPoint = table.Column<int>(type: "integer", nullable: false),
                    DailyKillCount = table.Column<int>(type: "integer", nullable: false),
                    DailyDeathCount = table.Column<int>(type: "integer", nullable: false),
                    CurrentDeckId = table.Column<int>(type: "integer", nullable: false),
                    OriginClass = table.Column<int>(type: "integer", nullable: false),
                    PhaseUpdatedAt = table.Column<long>(type: "bigint", nullable: false),
                    EnergyPoint = table.Column<int>(type: "integer", nullable: false),
                    AdsViewCount = table.Column<int>(type: "integer", nullable: false),
                    AdsViewPoint = table.Column<int>(type: "integer", nullable: false),
                    AdsDay = table.Column<int>(type: "integer", nullable: false),
                    CaptchaReauthLevel = table.Column<int>(type: "integer", nullable: false),
                    CaptchaNextAuthAt = table.Column<long>(type: "bigint", nullable: false),
                    LastServerChangeAt = table.Column<long>(type: "bigint", nullable: false),
                    LastRebirthAt = table.Column<long>(type: "bigint", nullable: false),
                    EscapeStageId = table.Column<int>(type: "integer", nullable: false),
                    EscapeX = table.Column<float>(type: "real", nullable: false),
                    EscapeY = table.Column<float>(type: "real", nullable: false),
                    EscapeZ = table.Column<float>(type: "real", nullable: false),
                    EscapeWarpAt = table.Column<long>(type: "bigint", nullable: false),
                    LastDailyResetAt = table.Column<long>(type: "bigint", nullable: false),
                    LastWeeklyResetAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_profiles", x => x.CharacterId);
                });

            migrationBuilder.CreateTable(
                name: "character_skill_decks",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    DeckId = table.Column<int>(type: "integer", nullable: false),
                    SlotId = table.Column<int>(type: "integer", nullable: false),
                    SkillId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_skill_decks", x => new { x.CharacterId, x.DeckId, x.SlotId });
                });

            migrationBuilder.CreateTable(
                name: "character_slot_bindings",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Owner = table.Column<long>(type: "bigint", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_slot_bindings", x => new { x.CharacterId, x.Kind, x.Owner, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_storage_items",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    ItemIndex = table.Column<int>(type: "integer", nullable: false),
                    StackCount = table.Column<int>(type: "integer", nullable: false),
                    SmeltingLevel = table.Column<int>(type: "integer", nullable: false),
                    Durability = table.Column<int>(type: "integer", nullable: false),
                    TranceStep = table.Column<int>(type: "integer", nullable: false),
                    RefineStep = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Exp = table.Column<int>(type: "integer", nullable: false),
                    HoleCount = table.Column<int>(type: "integer", nullable: false),
                    PeriodEndTime = table.Column<int>(type: "integer", nullable: false),
                    AcquisitionPath = table.Column<int>(type: "integer", nullable: false),
                    AcquisitionPathValue = table.Column<int>(type: "integer", nullable: false),
                    Options = table.Column<string>(type: "text", nullable: false),
                    StoredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_storage_items", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "character_tutorials",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    TutorialGroupId = table.Column<int>(type: "integer", nullable: false),
                    ClearedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_tutorials", x => new { x.CharacterId, x.TutorialGroupId });
                });

            migrationBuilder.CreateTable(
                name: "character_unsealing_slots",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    ItemIndex = table.Column<int>(type: "integer", nullable: false),
                    StartTime = table.Column<long>(type: "bigint", nullable: false),
                    Duration = table.Column<int>(type: "integer", nullable: false),
                    AccelerateSeconds = table.Column<int>(type: "integer", nullable: false),
                    SupportCount = table.Column<int>(type: "integer", nullable: false),
                    IsSupportable = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_unsealing_slots", x => new { x.CharacterId, x.Slot });
                });

            migrationBuilder.CreateTable(
                name: "character_waypoints",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    WaypointId = table.Column<int>(type: "integer", nullable: false),
                    OpenedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_waypoints", x => new { x.CharacterId, x.WaypointId });
                });

            migrationBuilder.CreateTable(
                name: "chat_blocks",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    BlockedId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chat_blocks", x => new { x.CharacterId, x.BlockedId });
                });

            migrationBuilder.CreateTable(
                name: "dominion_appointments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DominionId = table.Column<int>(type: "integer", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Tid = table.Column<int>(type: "integer", nullable: false),
                    TargetId = table.Column<long>(type: "bigint", nullable: false),
                    TargetName = table.Column<string>(type: "text", nullable: false),
                    WorldId = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    EndAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_appointments", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "dominion_currencies",
                columns: table => new
                {
                    DominionId = table.Column<int>(type: "integer", nullable: false),
                    CostType = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false),
                    GivenToGuilds = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_currencies", x => new { x.DominionId, x.CostType });
                });

            migrationBuilder.CreateTable(
                name: "dominion_histories",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DominionId = table.Column<int>(type: "integer", nullable: false),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    HistoryType = table.Column<int>(type: "integer", nullable: false),
                    TaxRate = table.Column<int>(type: "integer", nullable: false),
                    PrizeTid = table.Column<int>(type: "integer", nullable: false),
                    TitleTid = table.Column<int>(type: "integer", nullable: false),
                    WantedTid = table.Column<int>(type: "integer", nullable: false),
                    ImperialOrderTid = table.Column<int>(type: "integer", nullable: false),
                    SenderId = table.Column<long>(type: "bigint", nullable: false),
                    SenderName = table.Column<string>(type: "text", nullable: false),
                    ReceiverId = table.Column<long>(type: "bigint", nullable: false),
                    ReceiverName = table.Column<string>(type: "text", nullable: false),
                    CostType = table.Column<int>(type: "integer", nullable: false),
                    CostValue = table.Column<long>(type: "bigint", nullable: false),
                    IsStorage = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_histories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "dominion_wanted",
                columns: table => new
                {
                    TargetCharacterId = table.Column<long>(type: "bigint", nullable: false),
                    DominionPkTid = table.Column<int>(type: "integer", nullable: false),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    StartAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    EndAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominion_wanted", x => x.TargetCharacterId);
                });

            migrationBuilder.CreateTable(
                name: "dominions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false),
                    OwnerGuildId = table.Column<long>(type: "bigint", nullable: false),
                    OccupiedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    TaxRate = table.Column<int>(type: "integer", nullable: false),
                    TaxRateNew = table.Column<int>(type: "integer", nullable: false),
                    TaxRateGold = table.Column<int>(type: "integer", nullable: false),
                    TaxRateNewGold = table.Column<int>(type: "integer", nullable: false),
                    TaxRateUpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ImperialOrder = table.Column<int>(type: "integer", nullable: false),
                    ImperialOrderEndAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    ImperialOrderCount = table.Column<int>(type: "integer", nullable: false),
                    CaptureMapColorId = table.Column<int>(type: "integer", nullable: false),
                    Proclamation = table.Column<string>(type: "text", nullable: false),
                    LastMailSentAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dominions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "friend_requests",
                columns: table => new
                {
                    SenderId = table.Column<long>(type: "bigint", nullable: false),
                    ReceiverId = table.Column<long>(type: "bigint", nullable: false),
                    RequestedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_friend_requests", x => new { x.SenderId, x.ReceiverId });
                });

            migrationBuilder.CreateTable(
                name: "great_buildings",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    BuildingUid = table.Column<int>(type: "integer", nullable: false),
                    Opened = table.Column<bool>(type: "boolean", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    UpgradeEndAt = table.Column<long>(type: "bigint", nullable: false),
                    LastHarvestTime = table.Column<long>(type: "bigint", nullable: false),
                    TreasureCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_great_buildings", x => new { x.CharacterId, x.BuildingUid });
                });

            migrationBuilder.CreateTable(
                name: "guild_currencies",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    CostType = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_currencies", x => new { x.GuildId, x.CostType });
                });

            migrationBuilder.CreateTable(
                name: "guild_develops",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    DevId = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Exp = table.Column<int>(type: "integer", nullable: false),
                    LevelupEndAt = table.Column<long>(type: "bigint", nullable: false),
                    LevelupMaxTime = table.Column<int>(type: "integer", nullable: false),
                    SkillEndAt = table.Column<long>(type: "bigint", nullable: false),
                    SkillPoint = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_develops", x => new { x.GuildId, x.DevId });
                });

            migrationBuilder.CreateTable(
                name: "guild_donations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    CostType = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_donations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_gifts",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    GiftId = table.Column<int>(type: "integer", nullable: false),
                    TabType = table.Column<int>(type: "integer", nullable: false),
                    SenderId = table.Column<long>(type: "bigint", nullable: false),
                    SenderName = table.Column<string>(type: "text", nullable: false),
                    IsOpen = table.Column<bool>(type: "boolean", nullable: false),
                    GainType = table.Column<int>(type: "integer", nullable: false),
                    GainSubType = table.Column<int>(type: "integer", nullable: false),
                    GainValue = table.Column<int>(type: "integer", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    EndAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_gifts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_grade_names",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    Grade = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_grade_names", x => new { x.GuildId, x.Grade });
                });

            migrationBuilder.CreateTable(
                name: "guild_histories",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    HistoryIndex = table.Column<int>(type: "integer", nullable: false),
                    HistoryGroup = table.Column<int>(type: "integer", nullable: false),
                    HistorySubGroup = table.Column<int>(type: "integer", nullable: false),
                    MemberId = table.Column<long>(type: "bigint", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false),
                    Num = table.Column<long>(type: "bigint", nullable: false),
                    CostType = table.Column<int>(type: "integer", nullable: false),
                    CostValue = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_histories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_join_requests",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    RequestedBy = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_join_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_members",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    Grade = table.Column<int>(type: "integer", nullable: false),
                    CustomTitle = table.Column<string>(type: "text", nullable: false),
                    PositionNum = table.Column<int>(type: "integer", nullable: false),
                    PartnerMemberId = table.Column<long>(type: "bigint", nullable: false),
                    JoinedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Authorities = table.Column<string>(type: "text", nullable: false),
                    CostGiveCount = table.Column<int>(type: "integer", nullable: false),
                    LastSupplyAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_members", x => x.CharacterId);
                });

            migrationBuilder.CreateTable(
                name: "guild_options",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    OptionType = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_options", x => new { x.GuildId, x.OptionType });
                });

            migrationBuilder.CreateTable(
                name: "guild_painting_trades",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    UserEventId = table.Column<int>(type: "integer", nullable: false),
                    OwnerCharacterId = table.Column<long>(type: "bigint", nullable: false),
                    RegItemId = table.Column<int>(type: "integer", nullable: false),
                    RegItemCount = table.Column<int>(type: "integer", nullable: false),
                    ExchangeItemId = table.Column<int>(type: "integer", nullable: false),
                    ExchangeItemCount = table.Column<int>(type: "integer", nullable: false),
                    Exchanged = table.Column<bool>(type: "boolean", nullable: false),
                    ExchangerCharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Complete = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_painting_trades", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_relations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    TargetGuildId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_relations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_tournament_entries",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    Num = table.Column<int>(type: "integer", nullable: false),
                    AppliedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Skills = table.Column<string>(type: "text", nullable: false),
                    SkillPoint = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_tournament_entries", x => x.GuildId);
                });

            migrationBuilder.CreateTable(
                name: "guild_translations",
                columns: table => new
                {
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    ContentsIndex = table.Column<int>(type: "integer", nullable: false),
                    LanguageIdx = table.Column<int>(type: "integer", nullable: false),
                    Text = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_translations", x => new { x.GuildId, x.ContentsIndex, x.LanguageIdx });
                });

            migrationBuilder.CreateTable(
                name: "guild_wanted",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    TargetCharacterId = table.Column<long>(type: "bigint", nullable: false),
                    Grade = table.Column<int>(type: "integer", nullable: false),
                    KillCountLimit = table.Column<int>(type: "integer", nullable: false),
                    KillCount = table.Column<int>(type: "integer", nullable: false),
                    EndAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_wanted", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guild_war_results",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    SiteId = table.Column<int>(type: "integer", nullable: false),
                    Cycle = table.Column<long>(type: "bigint", nullable: false),
                    Round = table.Column<int>(type: "integer", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    WorldId = table.Column<int>(type: "integer", nullable: false),
                    WinnerGuildId = table.Column<long>(type: "bigint", nullable: false),
                    LoserGuildId = table.Column<long>(type: "bigint", nullable: false),
                    WinnerScore = table.Column<long>(type: "bigint", nullable: false),
                    LoserScore = table.Column<long>(type: "bigint", nullable: false),
                    MvpCharacterId = table.Column<long>(type: "bigint", nullable: false),
                    MvpName = table.Column<string>(type: "text", nullable: false),
                    CalledGame = table.Column<bool>(type: "boolean", nullable: false),
                    EndedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guild_war_results", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "guilds",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    WorldId = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Mark = table.Column<int>(type: "integer", nullable: false),
                    MarkEdge = table.Column<int>(type: "integer", nullable: false),
                    JoinType = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Exp = table.Column<long>(type: "bigint", nullable: false),
                    Pr = table.Column<string>(type: "text", nullable: false),
                    Notice = table.Column<string>(type: "text", nullable: false),
                    MasterId = table.Column<long>(type: "bigint", nullable: false),
                    MasterName = table.Column<string>(type: "text", nullable: false),
                    JoinLimitCombatPoint = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    GiftLevel = table.Column<int>(type: "integer", nullable: false),
                    GiftExp = table.Column<int>(type: "integer", nullable: false),
                    GiftBoxKey = table.Column<int>(type: "integer", nullable: false),
                    LastBoxOpenTime = table.Column<long>(type: "bigint", nullable: false),
                    RecommendDevelopIndex = table.Column<int>(type: "integer", nullable: false),
                    Tendency = table.Column<int>(type: "integer", nullable: false),
                    ShopState = table.Column<int>(type: "integer", nullable: false),
                    ShopSellCostType = table.Column<int>(type: "integer", nullable: false),
                    ShopSellCount = table.Column<int>(type: "integer", nullable: false),
                    ShopSellRemain = table.Column<int>(type: "integer", nullable: false),
                    ShopSellPrice = table.Column<int>(type: "integer", nullable: false),
                    ShopIncome = table.Column<long>(type: "bigint", nullable: false),
                    ShopEndTime = table.Column<long>(type: "bigint", nullable: false),
                    CommandMarkIdx = table.Column<int>(type: "integer", nullable: false),
                    CommandMarkTargetId = table.Column<long>(type: "bigint", nullable: false),
                    CommandMarkTargetName = table.Column<string>(type: "text", nullable: false),
                    ExpeditionTickets = table.Column<int>(type: "integer", nullable: false),
                    ExpeditionTicketDate = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ActiveExpeditionId = table.Column<int>(type: "integer", nullable: false),
                    ActiveExpeditionEndAt = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_guilds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "hall_of_hero_votes",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    VoterId = table.Column<long>(type: "bigint", nullable: false),
                    TargetId = table.Column<long>(type: "bigint", nullable: false),
                    Day = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_hall_of_hero_votes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "mails",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ReceiverId = table.Column<long>(type: "bigint", nullable: false),
                    SenderId = table.Column<long>(type: "bigint", nullable: true),
                    SenderName = table.Column<string>(type: "text", nullable: false),
                    ReceiverName = table.Column<string>(type: "text", nullable: false),
                    MailType = table.Column<int>(type: "integer", nullable: false),
                    Title = table.Column<string>(type: "text", nullable: false),
                    SubTitle = table.Column<string>(type: "text", nullable: false),
                    Contents = table.Column<string>(type: "text", nullable: false),
                    TitleIdx = table.Column<int>(type: "integer", nullable: false),
                    SubTitleIdx = table.Column<int>(type: "integer", nullable: false),
                    ContentsIdx = table.Column<int>(type: "integer", nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    IsRead = table.Column<bool>(type: "boolean", nullable: false),
                    GiftReceived = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mails", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "pk_wanted",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RegistrantId = table.Column<long>(type: "bigint", nullable: false),
                    TargetId = table.Column<long>(type: "bigint", nullable: false),
                    PrizeType = table.Column<int>(type: "integer", nullable: false),
                    Prize = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pk_wanted", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ranking_reward_claims",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    RankingType = table.Column<int>(type: "integer", nullable: false),
                    Day = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ranking_reward_claims", x => new { x.CharacterId, x.RankingType, x.Day });
                });

            migrationBuilder.CreateTable(
                name: "siege_bids",
                columns: table => new
                {
                    SiegeTid = table.Column<int>(type: "integer", nullable: false),
                    GuildId = table.Column<long>(type: "bigint", nullable: false),
                    Value = table.Column<long>(type: "bigint", nullable: false),
                    BidAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_siege_bids", x => new { x.SiegeTid, x.GuildId });
                });

            migrationBuilder.CreateTable(
                name: "trade_listings",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SellerId = table.Column<long>(type: "bigint", nullable: false),
                    BuyerId = table.Column<long>(type: "bigint", nullable: true),
                    ItemUid = table.Column<long>(type: "bigint", nullable: false),
                    ItemIndex = table.Column<int>(type: "integer", nullable: false),
                    StackCount = table.Column<int>(type: "integer", nullable: false),
                    SmeltingLevel = table.Column<int>(type: "integer", nullable: false),
                    Durability = table.Column<int>(type: "integer", nullable: false),
                    TranceStep = table.Column<int>(type: "integer", nullable: false),
                    RefineStep = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Exp = table.Column<int>(type: "integer", nullable: false),
                    HoleCount = table.Column<int>(type: "integer", nullable: false),
                    AcquisitionPath = table.Column<int>(type: "integer", nullable: false),
                    AcquisitionPathValue = table.Column<int>(type: "integer", nullable: false),
                    Options = table.Column<string>(type: "text", nullable: false),
                    CostType = table.Column<int>(type: "integer", nullable: false),
                    Price = table.Column<long>(type: "bigint", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    RegisteredAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    SoldAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trade_listings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "whisper_messages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    SenderId = table.Column<long>(type: "bigint", nullable: false),
                    ReceiverId = table.Column<long>(type: "bigint", nullable: false),
                    Message = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    SentAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    HiddenForSender = table.Column<bool>(type: "boolean", nullable: false),
                    HiddenForReceiver = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_whisper_messages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "characters",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    AccountId = table.Column<long>(type: "bigint", nullable: false),
                    WorldId = table.Column<int>(type: "integer", nullable: false),
                    Slot = table.Column<int>(type: "integer", nullable: false),
                    Name = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false, collation: "NOCASE"),
                    ClassId = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Exp = table.Column<long>(type: "bigint", nullable: false),
                    CombatPoint = table.Column<int>(type: "integer", nullable: false),
                    PlaytimeSeconds = table.Column<int>(type: "integer", nullable: false),
                    HairColorIndex = table.Column<int>(type: "integer", nullable: false),
                    ClothesColorIndex = table.Column<int>(type: "integer", nullable: false),
                    CostumeId = table.Column<int>(type: "integer", nullable: false),
                    stage_id = table.Column<int>(type: "integer", nullable: false),
                    pos_x = table.Column<float>(type: "real", nullable: false),
                    pos_y = table.Column<float>(type: "real", nullable: false),
                    pos_z = table.Column<float>(type: "real", nullable: false),
                    hp = table.Column<int>(type: "integer", nullable: false),
                    mana = table.Column<int>(type: "integer", nullable: false),
                    vigor = table.Column<int>(type: "integer", nullable: false),
                    rage = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastLoginAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_characters", x => x.Id);
                    table.ForeignKey(
                        name: "FK_characters_accounts_AccountId",
                        column: x => x.AccountId,
                        principalTable: "accounts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mail_attachments",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MailId = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "integer", nullable: false),
                    Index = table.Column<int>(type: "integer", nullable: false),
                    Count = table.Column<long>(type: "bigint", nullable: false),
                    SmeltingLevel = table.Column<int>(type: "integer", nullable: false)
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

            migrationBuilder.CreateTable(
                name: "character_currencies",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    CostSubType = table.Column<int>(type: "integer", nullable: false),
                    Amount = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_currencies", x => new { x.CharacterId, x.CostSubType });
                    table.ForeignKey(
                        name: "FK_character_currencies_characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "character_customization",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<int>(type: "integer", nullable: false),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_customization", x => x.Id);
                    table.ForeignKey(
                        name: "FK_character_customization_characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "character_items",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    ItemIndex = table.Column<int>(type: "integer", nullable: false),
                    StackCount = table.Column<int>(type: "integer", nullable: false),
                    SmeltingLevel = table.Column<int>(type: "integer", nullable: false),
                    Durability = table.Column<int>(type: "integer", nullable: false),
                    TranceStep = table.Column<int>(type: "integer", nullable: false),
                    RefineStep = table.Column<int>(type: "integer", nullable: false),
                    Level = table.Column<int>(type: "integer", nullable: false),
                    Exp = table.Column<int>(type: "integer", nullable: false),
                    HoleCount = table.Column<int>(type: "integer", nullable: false),
                    IsEquipped = table.Column<bool>(type: "boolean", nullable: false),
                    EquipSlot = table.Column<int>(type: "integer", nullable: true),
                    IsLocked = table.Column<bool>(type: "boolean", nullable: false),
                    PeriodEndTime = table.Column<int>(type: "integer", nullable: false),
                    LastUsedTime = table.Column<long>(type: "bigint", nullable: false),
                    AcquisitionPath = table.Column<int>(type: "integer", nullable: false),
                    AcquisitionPathValue = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_character_items_characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "character_options",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    OptionType = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_options", x => new { x.CharacterId, x.OptionType });
                    table.ForeignKey(
                        name: "FK_character_options_characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "character_quests",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    QuestIndex = table.Column<int>(type: "integer", nullable: false),
                    State = table.Column<int>(type: "integer", nullable: false),
                    CurrentCount = table.Column<int>(type: "integer", nullable: false),
                    QuestType = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_quests", x => new { x.CharacterId, x.QuestIndex });
                    table.ForeignKey(
                        name: "FK_character_quests_characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "character_quickslots",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    SlotIndex = table.Column<int>(type: "integer", nullable: false),
                    ItemIndex = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_quickslots", x => new { x.CharacterId, x.SlotIndex });
                    table.ForeignKey(
                        name: "FK_character_quickslots_characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "character_skills",
                columns: table => new
                {
                    CharacterId = table.Column<long>(type: "bigint", nullable: false),
                    SkillIndex = table.Column<int>(type: "integer", nullable: false),
                    SkillLevel = table.Column<int>(type: "integer", nullable: false),
                    DeckSlot = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_skills", x => new { x.CharacterId, x.SkillIndex });
                    table.ForeignKey(
                        name: "FK_character_skills_characters_CharacterId",
                        column: x => x.CharacterId,
                        principalTable: "characters",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "character_item_options",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Type = table.Column<int>(type: "integer", nullable: false),
                    Value = table.Column<int>(type: "integer", nullable: false),
                    ItemId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_character_item_options", x => x.Id);
                    table.ForeignKey(
                        name: "FK_character_item_options_character_items_ItemId",
                        column: x => x.ItemId,
                        principalTable: "character_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_accounts_Login",
                table: "accounts",
                column: "Login",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_accounts_PlayerKey",
                table: "accounts",
                column: "PlayerKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_character_buff_CharacterId",
                table: "character_buff",
                column: "CharacterId");

            migrationBuilder.CreateIndex(
                name: "IX_character_customization_CharacterId",
                table: "character_customization",
                column: "CharacterId");

            migrationBuilder.CreateIndex(
                name: "IX_character_death_penalties_CharacterId",
                table: "character_death_penalties",
                column: "CharacterId");

            migrationBuilder.CreateIndex(
                name: "IX_character_friends_FriendId",
                table: "character_friends",
                column: "FriendId");

            migrationBuilder.CreateIndex(
                name: "IX_character_item_options_ItemId",
                table: "character_item_options",
                column: "ItemId");

            migrationBuilder.CreateIndex(
                name: "IX_character_items_CharacterId_ItemIndex",
                table: "character_items",
                columns: new[] { "CharacterId", "ItemIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_character_pk_history_CharacterId_At",
                table: "character_pk_history",
                columns: new[] { "CharacterId", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_character_storage_items_CharacterId_Kind_ItemIndex",
                table: "character_storage_items",
                columns: new[] { "CharacterId", "Kind", "ItemIndex" });

            migrationBuilder.CreateIndex(
                name: "IX_characters_AccountId_WorldId_Slot",
                table: "characters",
                columns: new[] { "AccountId", "WorldId", "Slot" });

            migrationBuilder.CreateIndex(
                name: "IX_characters_Name",
                table: "characters",
                column: "Name",
                unique: true);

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
                name: "IX_guild_war_results_Kind_SiteId_Cycle_Round_Slot_WorldId",
                table: "guild_war_results",
                columns: new[] { "Kind", "SiteId", "Cycle", "Round", "Slot", "WorldId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_guild_war_results_WinnerGuildId",
                table: "guild_war_results",
                column: "WinnerGuildId");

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
                name: "character_buff");

            migrationBuilder.DropTable(
                name: "character_content_progress");

            migrationBuilder.DropTable(
                name: "character_costumes");

            migrationBuilder.DropTable(
                name: "character_currencies");

            migrationBuilder.DropTable(
                name: "character_customization");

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
                name: "character_item_options");

            migrationBuilder.DropTable(
                name: "character_masteries");

            migrationBuilder.DropTable(
                name: "character_options");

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
                name: "character_quests");

            migrationBuilder.DropTable(
                name: "character_quickslots");

            migrationBuilder.DropTable(
                name: "character_skill_decks");

            migrationBuilder.DropTable(
                name: "character_skills");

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
                name: "guild_war_results");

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
                name: "character_items");

            migrationBuilder.DropTable(
                name: "mails");

            migrationBuilder.DropTable(
                name: "characters");

            migrationBuilder.DropTable(
                name: "accounts");
        }
    }
}
