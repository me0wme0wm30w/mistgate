namespace Mistgate.Admin.Announcements;

/// <summary>A notice was shown: to how many players of this node (other nodes show it to theirs).</summary>
public sealed record AdminNoticeResult(int Recipients);
