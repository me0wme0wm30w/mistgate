namespace Mistgate.Game.Chatting;

/// <summary>
/// Chat channel ids carried in the chat message type. Values follow the client's channel order (none, world, guild,
/// party, system, squad, battlefield, whisper, alliance).
/// </summary>
public static class ChatChannel
{
    public const int None = 0;
    public const int World = 1;
    public const int Guild = 2;
    public const int Party = 3;
    public const int System = 4;
    public const int Squad = 5;
    public const int Battlefield = 6;
    public const int Whisper = 7;
    public const int Alliance = 8;
}
