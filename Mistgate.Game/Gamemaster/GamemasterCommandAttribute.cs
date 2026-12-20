namespace Mistgate.Game.Gamemaster;

/// <summary>The chat word (lower case, without the slash) an <see cref="IGamemasterCommand"/> answers to.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GamemasterCommandAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}
