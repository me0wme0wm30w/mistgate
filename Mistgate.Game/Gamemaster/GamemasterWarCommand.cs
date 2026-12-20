using Mistgate.Game.GuildWars;
using Mistgate.Game.Guilds;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Gamemaster;

/// <summary>
/// /war ...: operator control of the guild war calendar (GuildWarRegistry.Force / CutCurrent / ClearForce).
///   /war status                    phase of every guild war site
///   /war open &lt;kind&gt; [site] [sec]
///                                  open tournament application / siege auction now (then the bracket / attacker)
///   /war start &lt;kind&gt; [site] [round] [battleSec] [readySec]
///                                  open a war's battlefield now (ready, battle, 300 s result)
///   /war end &lt;kind&gt; [site] | /war clear &lt;kind&gt; [site]
///                                  end the running phase now / back to the table schedule
///   /war fund &lt;moneyId&gt; &lt;amount&gt;
///                                  add guild funds to your guild (siege bids, weapons, traps)
///   /war dev &lt;devId&gt; &lt;level&gt;
///                                  set a guild development level of your guild (war entry requirements)
///   (kind = tournament, sabuk, siege, strongpoint, plunder, darkaltar)
/// </summary>
[GamemasterCommand("war")]
public sealed class GamemasterWarCommand(GuildWarRegistry wars, GuildService guilds, GuildDevelopService develop)
    : IGamemasterCommand
{
    private const int DefaultFundMoneyId = 92;
    private const int DefaultFundAmount = 1_000_000;
    private const int DefaultApplicationSeconds = 600;
    private const int DefaultReadySeconds = 60;
    private const int DefaultBattleSeconds = 1800;

    /// <summary>Last second <see cref="DateTimeOffset"/> can show (9999-12-31 23:59:59).</summary>
    private const long MaxDisplayableUnixSeconds = 253402300799;

    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, GamemasterArgs args)
    {
        var subcommand = args[1].ToLowerInvariant();

        if (subcommand is "" or "status")
        {
            return "gm: " + string.Join(", ", wars.Sites.Select(DescribeSite));
        }

        if (subcommand == "fund")
        {
            return await FundAsync(me, args);
        }

        if (subcommand == "dev")
        {
            return await DevelopAsync(me, args);
        }

        if (!Enum.TryParse<GuildWarKind>(args[2], true, out var kind))
        {
            return "gm: usage /war status|open|start|end|clear|fund <kind> [site] ...";
        }

        var defaultSiteId = wars.Sites.FirstOrDefault(site => site.Kind == kind)?.SiteId ?? 1;
        var target = new GuildWarSite(kind, args.Int(3, defaultSiteId));

        return await ScheduleAsync(subcommand, target, args);
    }

    private string DescribeSite(GuildWarSite site)
    {
        return $"{site.Kind}:{site.SiteId}={wars.Current(site).Phase}r{wars.Current(site).Round}";
    }

    private async Task<string> FundAsync(PlayerEntity me, GamemasterArgs args)
    {
        if (await guilds.MineAsync(me.CharacterId) is not (var guild, _))
        {
            return "gm: not in a guild";
        }

        var moneyId = args.Int(2, DefaultFundMoneyId);
        var currency = await guilds.AddCurrencyAsync(guild.Id, moneyId, args.Int(3, DefaultFundAmount));
        await guilds.SaveAsync();

        return $"gm: guild {guild.Name} money {moneyId} = {currency?.CurrentValue}";
    }

    private async Task<string> DevelopAsync(PlayerEntity me, GamemasterArgs args)
    {
        if (await guilds.MineAsync(me.CharacterId) is not (var guild, _))
        {
            return "gm: not in a guild";
        }

        var development = await develop.GetAsync(guild.Id, args.Int(2, 0));
        development.Level = args.Int(3, 1);
        await guilds.SaveAsync();

        return $"gm: guild {guild.Name} dev {development.DevId} level {development.Level}";
    }

    /// <summary>open / start / end / clear of one site, then a calendar tick; answers with the site's phase.</summary>
    private async Task<string> ScheduleAsync(string subcommand, GuildWarSite site, GamemasterArgs args)
    {
        switch (subcommand)
        {
            case "open":
                wars.Force(site, GuildWarForceEntry.ApplicationPhases(args.Int(4, DefaultApplicationSeconds)));
                break;

            case "start":
                var phases = GuildWarForceEntry.BattlePhases(
                    args.Int(4, 1),
                    args.Int(5, DefaultBattleSeconds),
                    args.Int(6, DefaultReadySeconds));
                wars.Force(site, phases);
                break;

            case "end":
                if (!wars.CutCurrent(site))
                {
                    return "gm: nothing running";
                }

                break;

            case "clear":
                wars.ClearForce(site);
                break;

            default:
                return "gm: usage /war status|open|start|end|clear|fund";
        }

        await wars.TickAsync();

        var current = wars.Current(site);
        var until = DateTimeOffset.FromUnixTimeSeconds(Math.Min(current.End, MaxDisplayableUnixSeconds));

        return $"gm: war {site.Kind}:{site.SiteId} {current.Phase} round {current.Round} until {until:u}";
    }
}
