using Mistgate.Domain.Characters;
using Mistgate.Domain.Guilds;
using Mistgate.Game.Characters;
using Mistgate.Game.Costs;
using Mistgate.Game.Mail;
using Mistgate.Protocol;

namespace Mistgate.Game.Dominions;

/// <summary>
/// Dominion proclamation: the master of the clan ruling a dominion mails every other member. The rules
/// (<see cref="DominionMailRule"/>) set the cooldown between proclamations, a cost paid once per proclamation and how
/// long the mails are kept. The send time is stored on the dominion so the client can show the remaining cooldown.
/// </summary>
public sealed class DominionMailService(
    DominionService dominions,
    MailService mail,
    CharacterService characters,
    CharacterCostService costs)
{
    public async Task<DominionMailOutcome> SendAsync(long? characterId, int dominionId, _send_mail_data? letter)
    {
        if (dominions.Row(dominionId) is null)
        {
            return new((int)PacketError.MailDominionWrongType, 0, null);
        }

        var (dominion, guild, master, ownerError) = await dominions.AsOwnerMasterAsync(
            characterId,
            dominionId,
            PacketError.MailDominionNotOwnGuild,
            PacketError.MailDominionFailAuth);
        var lastSent = (ulong)UnixTime.Seconds(dominion.LastMailSentAt);

        if (ownerError == PacketError.GuildNotMember)
        {
            return new((int)PacketError.MailDominionNotExistsGuild, lastSent, null);
        }

        if (ownerError != PacketError.None)
        {
            return new((int)ownerError, lastSent, null);
        }

        var rule = DominionMailRule.For(dominions.Guilds.Data, dominionId);
        var (error, sender) = await CheckSenderAsync(dominion.LastMailSentAt, rule, letter, master.CharacterId);
        if (sender is null)
        {
            return new(error, lastSent, null);
        }

        var delivered = await MailMembersAsync(guild, sender, letter!, rule);
        if (delivered == 0)
        {
            return new((int)PacketError.MailDominionNotExistsMember, lastSent, null);
        }

        var balance = rule.CostValue > 0
            ? await costs.SpendAsync(sender.Id, rule.CostType, rule.CostValue)
            : null;

        dominion.LastMailSentAt = DateTime.UtcNow;
        await dominions.Guilds.SaveAsync();

        return new(0, (ulong)UnixTime.Seconds(dominion.LastMailSentAt), balance);
    }

    /// <summary>Checks the cooldown, the letter and the master's balance. Returns the paying sender when all pass.</summary>
    private async Task<(int Error, Character? Sender)> CheckSenderAsync(
        DateTime? lastMailSentAt,
        DominionMailRule rule,
        _send_mail_data? letter,
        long masterId)
    {
        if (UnixTime.Seconds(lastMailSentAt) + rule.DelaySeconds > UnixTime.Seconds(DateTime.UtcNow))
        {
            return ((int)PacketError.MailDominionCoolTime, null);
        }

        var invalid = MailService.Validate(letter);
        if (invalid != 0)
        {
            return (invalid, null);
        }

        if (await characters.FindAsync(masterId) is not { } sender)
        {
            return ((int)PacketError.CommonNotExistsCharacter, null);
        }

        if (rule.CostValue > 0 && await costs.BalanceAsync(sender.Id, rule.CostType) < rule.CostValue)
        {
            return ((int)PacketError.MailSendCostNotEnough, null);
        }

        return (0, sender);
    }

    /// <summary>Mails every other guild member. Returns how many mails went out.</summary>
    private async Task<int> MailMembersAsync(Guild guild, Character sender, _send_mail_data letter, DominionMailRule rule)
    {
        TimeSpan? lifetime = rule.DurationSeconds > 0 ? TimeSpan.FromSeconds(rule.DurationSeconds) : null;
        var delivered = 0;

        foreach (var member in await dominions.Guilds.MembersAsync(guild.Id))
        {
            if (member.CharacterId == sender.Id)
            {
                continue;
            }

            if (await characters.FindAsync(member.CharacterId) is not { } recipient)
            {
                continue;
            }

            var sent = await mail.SendAsync(sender, recipient, letter, lifetime);
            if (sent.Result == 0)
            {
                delivered++;
            }
        }

        return delivered;
    }
}
