using System.Globalization;
using Mistgate.Domain.Items;
using Mistgate.Protocol;

namespace Mistgate.Game.Items;

/// <summary>Stores random options as "type:value;type:value" and turns stored options into their packet form.</summary>
internal static class ItemOptionCodec
{
    public static string Encode(IEnumerable<ItemOption> options)
    {
        return string.Join(';', options.Select(option => $"{option.Type}:{option.Value}"));
    }

    public static List<ItemOption> Decode(string payload)
    {
        var entries = payload
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.Split(':'))
            .Where(parts => parts.Length >= 2);

        return entries
            .Select(parts => new ItemOption
            {
                Type = int.Parse(parts[0], CultureInfo.InvariantCulture),
                Value = int.Parse(parts[1], CultureInfo.InvariantCulture),
            })
            .ToList();
    }

    public static IEnumerable<ItemOptionInfo> Infos(IEnumerable<ItemOption> options)
    {
        return options.Select((option, index) => new ItemOptionInfo
        {
            Index = (uint)option.Type,
            Type = (uint)option.Type,
            Value = (uint)Math.Max(0, option.Value),
            Slot = (uint)(index + 1),
        });
    }
}
