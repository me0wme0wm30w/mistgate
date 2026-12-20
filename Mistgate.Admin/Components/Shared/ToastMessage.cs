namespace Mistgate.Admin.Components.Shared;

/// <summary>One notification of the panel (the result of an action).</summary>
public sealed record ToastMessage(long Id, ToastKind Kind, string Text);
