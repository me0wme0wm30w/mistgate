
namespace Mistgate.Game.Buffs;

/// <summary>
/// BUFF_OVERLAPCALL row: while a buff of the group has Min..Max stacks, AttachBuffID is attached and DetachBuffID removed.
/// </summary>
public sealed record BuffOverlapCall(
    int Id,
    int GroupId,
    int Level,
    int MinStacks,
    int MaxStacks,
    int[] Attach,
    int[] Detach);
