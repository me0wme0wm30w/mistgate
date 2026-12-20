using System.Collections.Concurrent;
using Mistgate.Game.Runtime;
using Mistgate.Protocol;

namespace Mistgate.Game.Chatting;

/// <summary>
/// Recent clan chat per guild (the chatting server's backlog, sent when the clan chat opens). Kept in memory, newest
/// <see cref="Capacity"/> messages per guild.
/// Restart: snapshot; every guild's backlog is back as it was.
/// </summary>
public sealed class GuildChatBacklogRegistry : ISnapshotState<Dictionary<long, List<_save_chatmsg_info>>>
{
    public const int Capacity = 100;

    private readonly ConcurrentDictionary<long, Queue<_save_chatmsg_info>> _byGuild = new();

    public string StateKey => "chat.guild-backlog";

    public void Add(long guildId, _chatting_header header, string message, int type)
    {
        var backlog = _byGuild.GetOrAdd(guildId, _ => new Queue<_save_chatmsg_info>());
        lock (backlog)
        {
            backlog.Enqueue(new _save_chatmsg_info { ChatHeader = header, Msg = message, Type = type });
            while (backlog.Count > Capacity)
            {
                backlog.Dequeue();
            }
        }
    }

    /// <summary>The guild's backlog, oldest first.</summary>
    public List<_save_chatmsg_info> Of(long guildId)
    {
        if (!_byGuild.TryGetValue(guildId, out var backlog))
        {
            return [];
        }

        lock (backlog)
        {
            return backlog.ToList();
        }
    }

    public void Drop(long guildId) => _byGuild.TryRemove(guildId, out _);

    public Dictionary<long, List<_save_chatmsg_info>> Capture()
    {
        return _byGuild.Keys.ToDictionary(guildId => guildId, Of);
    }

    public Task RestoreAsync(Dictionary<long, List<_save_chatmsg_info>> snapshot)
    {
        foreach (var (guildId, messages) in snapshot)
        {
            _byGuild[guildId] = new Queue<_save_chatmsg_info>(messages.TakeLast(Capacity));
        }

        return Task.CompletedTask;
    }
}
