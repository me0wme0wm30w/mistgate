using Mistgate.Domain.Guilds;
using Mistgate.GameData;

namespace Mistgate.Game.Guilds;

/// <summary>
/// Guild expeditions (GUILD_EXPEDITION): daily tickets (GUILD_EXPEDITION_Ticket_Daily_Reset_Cnt), unlock by guild
/// development.
/// </summary>
public sealed class GuildExpeditionService(GuildService guilds, GuildDevelopService develop)
{
    private const int DefaultDailyTickets = 10;

    public int MaxTickets => guilds.Info("GUILD_EXPEDITION_Ticket_Daily_Reset_Cnt", DefaultDailyTickets);

    public void RefreshTickets(Guild guild)
    {
        var today = DateTime.UtcNow.Date;
        if (guild.ExpeditionTicketDate >= today)
        {
            return;
        }

        guild.ExpeditionTicketDate = today;
        guild.ExpeditionTickets = MaxTickets;
    }

    public CsvRow? Expedition(int id) => guilds.Data.Table("GUILD_EXPEDITION").Find("ExpdId", id);

    public async Task<bool> UnlockedAsync(Guild guild, CsvRow row)
    {
        var developmentId = row.Int("ExpdUnlockDevId");
        if (developmentId == 0)
        {
            return true;
        }

        var development = await develop.FindAsync(guild.Id, developmentId);

        return (development?.Level ?? 0) >= row.Int("ExpdUnlockDevLevel");
    }

    public static bool Active(Guild guild, int id) =>
        guild.ActiveExpeditionId == id && guild.ActiveExpeditionEndAt > UnixTime.Now;
}
