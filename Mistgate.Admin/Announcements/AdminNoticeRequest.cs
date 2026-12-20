namespace Mistgate.Admin.Announcements;

/// <summary>A server notice shown now to everyone online for <see cref="DurationSeconds"/>.</summary>
public sealed record AdminNoticeRequest(string Message, int DurationSeconds = 60);
