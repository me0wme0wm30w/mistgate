using Mistgate.Domain.Items;

namespace Mistgate.Game.Items.Enhancement;

/// <summary>
/// Pending random option candidates with their locked slots: "type:value" entries ';' separated, a locked slot's entry
/// carrying a third ":1" field. Readers of plain option payloads ignore the extra field.
/// </summary>
public static class RandomOptionPayload
{
    private const string LockedMark = "1";

    public static string Encode(IReadOnlyList<ItemOption> options, IReadOnlyCollection<int> lockedSlots)
    {
        return string.Join(';', options.Select((option, index) => lockedSlots.Contains(index + 1)
            ? $"{option.Type}:{option.Value}:{LockedMark}"
            : $"{option.Type}:{option.Value}"));
    }

    /// <summary>The locked option slots (1-based, as in the option list sent to the client).</summary>
    public static List<int> LockedSlots(string payload)
    {
        return payload
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .Select(entry => entry.Split(':'))
            .Where(fields => fields.Length >= 2)
            .Select((fields, index) => (Slot: index + 1, Locked: fields.Length >= 3 && fields[2] == LockedMark))
            .Where(entry => entry.Locked)
            .Select(entry => entry.Slot)
            .ToList();
    }
}
