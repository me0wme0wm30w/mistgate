namespace Mistgate.Game.Cluster;

/// <summary>
/// A clan / alliance chat line posted on another node, for the local clan chat backlog (Header = serialized
/// _chatting_header).
/// </summary>
public sealed record GuildChatLine(string FromNode, long GuildId, byte[] Header, string Msg, int Type);
