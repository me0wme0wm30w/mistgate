namespace Mistgate.Domain.Chatting;

/// <summary>A persisted whisper (private chat) line, kept for the whisper history window.</summary>
public sealed class WhisperMessage
{
    public long Id { get; set; }
    public long SenderId { get; set; }
    public long ReceiverId { get; set; }
    public string Message { get; set; } = "";
    public DateTime SentAt { get; set; } = DateTime.UtcNow;

    /// <summary>The sender removed the conversation from its whisper list.</summary>
    public bool HiddenForSender { get; set; }

    /// <summary>The receiver removed the conversation from its whisper list.</summary>
    public bool HiddenForReceiver { get; set; }
}
