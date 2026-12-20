using Microsoft.Extensions.Logging;
using Mistgate.Domain.Dominions;
using Mistgate.Protocol;

namespace Mistgate.Game.Dominions;

/// <summary>
/// Who holds a dominion / war site, and what follows when it changes hands (a war won, an altar or sanctum occupied, the
/// holding guild disbanded):
/// <list type="bullet">
/// <item>the occupation time restarts and the previous holder's rule ends: imperial order, proclamation, capture map colour,
/// pending tax rate change and dominion mail cooldown are reset;</item>
/// <item>every appointment the previous holder made lapses (titles, official grades, prizes, sabuk guild titles, orders,
/// tax rates); title and official grade holders who are online are told they lost them;</item>
/// <item>the tax rates in force and the dominion storage stay with the dominion: the new holder collects and manages them
/// (tax rights follow the owner, <see cref="DominionService.InfoAsync"/>).</item>
/// </list>
/// </summary>
public sealed class DominionOwnershipService(DominionService dominions, ILogger<DominionOwnershipService> log)
{
    /// <summary>
    /// Give <paramref name="dominionId"/> to <paramref name="guildId"/> (0 = nobody). Returns the previous owner; nothing
    /// changes when the guild already holds it. Saves.
    /// </summary>
    public async Task<long> TransferAsync(int dominionId, long guildId)
    {
        var dominion = await dominions.GetAsync(dominionId);
        var previousOwner = dominion.OwnerGuildId;

        if (previousOwner == guildId)
        {
            await dominions.Guilds.SaveAsync();
            return previousOwner;
        }

        dominion.OwnerGuildId = guildId;
        dominion.OccupiedAt = guildId == 0 ? null : DateTime.UtcNow;
        ResetRule(dominion);

        var lapsed = await LapseAppointmentsAsync(dominionId);
        await dominions.Guilds.SaveAsync();
        await NotifyLapsedAsync(dominionId, previousOwner, lapsed);

        log.LogInformation("dominion {Dominion}: owner {Old} -> {New}", dominionId, previousOwner, guildId);

        return previousOwner;
    }

    /// <summary>A disbanded guild loses every dominion / site it held and its siege bids. Saves.</summary>
    public async Task ReleaseGuildAsync(long guildId)
    {
        foreach (var dominion in await dominions.OwnedByAsync(guildId))
        {
            await TransferAsync(dominion.Id, 0);
        }

        var bids = dominions.Guilds.Db.Set<SiegeBid>();
        bids.RemoveRange(bids.Where(bid => bid.GuildId == guildId));

        await dominions.Guilds.SaveAsync();
    }

    private static void ResetRule(Dominion dominion)
    {
        dominion.ImperialOrder = 0;
        dominion.ImperialOrderEndAt = null;
        dominion.ImperialOrderCount = 0;
        dominion.Proclamation = "";
        dominion.CaptureMapColorId = 0;
        dominion.LastMailSentAt = null;
        dominion.TaxRateNew = dominion.TaxRate;
        dominion.TaxRateNewGold = dominion.TaxRateGold;
    }

    private async Task<List<DominionAppointment>> LapseAppointmentsAsync(int dominionId)
    {
        var lapsed = new List<DominionAppointment>();

        foreach (var kind in Enum.GetValues<DominionAppointmentKind>())
        {
            lapsed.AddRange(await dominions.AppointmentsAsync(dominionId, kind));
        }

        lapsed.ForEach(dominions.Remove);

        return lapsed;
    }

    private async Task NotifyLapsedAsync(int dominionId, long previousOwner, List<DominionAppointment> lapsed)
    {
        foreach (var title in lapsed.Where(appointment => appointment.Kind == DominionAppointmentKind.Title))
        {
            var notice = new WORLD_CLIENT_DOMINION_GIVE_TITLE_TARGET_NOTIFY
            {
                DominionTid = dominionId,
                TargetUserUid = (ulong)title.TargetId,
                TitleTid = title.Tid,
                IsGive = false,
                GuildUid = (ulong)previousOwner,
            };

            await dominions.NotifyAsync(title.TargetId, PacketType.WorldClientDominionGiveTitleTargetNotify, notice);
        }

        foreach (var post in lapsed.Where(appointment => appointment.Kind == DominionAppointmentKind.OfficialGrade))
        {
            var notice = new WORLD_CLIENT_DOMINION_GIVE_OFFICIAL_GRADE_TARGET_NOTIFY
            {
                DominionTid = dominionId,
                TargetUserUid = (ulong)post.TargetId,
                OfficialTid = post.Tid,
                IsGive = false,
            };

            await dominions.NotifyAsync(post.TargetId, PacketType.WorldClientDominionGiveOfficialGradeTargetNotify, notice);
        }
    }
}
