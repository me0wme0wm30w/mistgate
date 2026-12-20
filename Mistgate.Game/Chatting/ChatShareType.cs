namespace Mistgate.Game.Chatting;

/// <summary>Chat header share type: what a chat line links to (the msg carries the payload).</summary>
public static class ChatShareType
{
    public const int None = 0;

    /// <summary>Inventory item: msg = "itemUid:itemIndex:smelting".</summary>
    public const int Item = 1;

    /// <summary>Location: msg = "stage:x,y,z".</summary>
    public const int Stage = 2;

    /// <summary>Exchange listing: msg = "tradeUid:itemIndex:smelting".</summary>
    public const int Trade = 3;

    /// <summary>Party invite link: msg = party uid.</summary>
    public const int Party = 4;
}
