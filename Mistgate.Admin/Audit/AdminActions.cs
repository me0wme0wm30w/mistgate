namespace Mistgate.Admin.Audit;

/// <summary>Action names written to the audit log.</summary>
public static class AdminActions
{
    public const string Setup = "admin.setup";
    public const string Login = "admin.login";
    public const string LoginFailed = "admin.login-failed";
    public const string PasswordChange = "admin.password";
    public const string AccountCreate = "admin.account-create";
    public const string AccountUpdate = "admin.account-update";
    public const string AccountDelete = "admin.account-delete";

    public const string SettingUpdate = "settings.update";
    public const string SettingReset = "settings.reset";

    public const string Kick = "player.kick";
    public const string Ban = "player.ban";
    public const string Unban = "player.unban";
    public const string Mute = "player.mute";
    public const string Unmute = "player.unmute";
    public const string Mail = "player.mail";
    public const string Teleport = "player.teleport";

    public const string NoticeSend = "notice.send";
    public const string NoticeSchedule = "notice.schedule";
    public const string NoticeCancel = "notice.cancel";

    public const string BossSpawn = "boss.spawn";
    public const string BossDespawn = "boss.despawn";
    public const string WarForce = "guildwar.force";
    public const string WarEnd = "guildwar.end";
    public const string WarClear = "guildwar.clear";
    public const string WarCancel = "guildwar.cancel";

    public const string Stop = "maintenance.stop";
}
