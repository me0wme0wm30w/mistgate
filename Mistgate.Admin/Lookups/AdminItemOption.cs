namespace Mistgate.Admin.Lookups;

/// <summary>An item of the ITEM table as the panel offers it: id, English name, grade and whether it stacks.</summary>
public sealed record AdminItemOption(int ItemId, string Name, int Grade, bool Stackable);
