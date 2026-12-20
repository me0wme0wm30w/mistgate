using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Mistgate.Config;
using Mistgate.Game.World;
using Mistgate.Net.Handling;

namespace Mistgate.Game.Gamemaster;

/// <summary>
/// GM chat slash commands (only when <see cref="DeveloperSettings.GamemasterCommands"/> is on), used for smoke tests and manual
/// testing. Each command is an <see cref="IGamemasterCommand"/> class found by its <see cref="GamemasterCommandAttribute"/>
/// and created from the packet's scope only when it is used.
/// </summary>
public sealed class GamemasterCommandService(ServerConfig config, IServiceProvider services)
{
    private static readonly IReadOnlyDictionary<string, Type> Commands = FindCommands();

    /// <summary>Runs a GM command line; returns the text to echo back, or null when the line is not a GM command.</summary>
    public async Task<string?> RunAsync(PacketContext ctx, PlayerEntity me, string line)
    {
        if (!config.Developer.GamemasterCommands)
        {
            return null;
        }

        var words = line.Trim().TrimStart('/').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0 || !Commands.TryGetValue(words[0].ToLowerInvariant(), out var type))
        {
            return null;
        }

        var command = (IGamemasterCommand)ActivatorUtilities.CreateInstance(services, type);

        return await command.RunAsync(ctx, me, new GamemasterArgs(words));
    }

    private static IReadOnlyDictionary<string, Type> FindCommands()
    {
        var commandTypes = typeof(IGamemasterCommand).Assembly
            .GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && typeof(IGamemasterCommand).IsAssignableFrom(type));

        return commandTypes
            .Select(type => (Type: type, Attribute: type.GetCustomAttribute<GamemasterCommandAttribute>()))
            .Where(command => command.Attribute is not null)
            .ToDictionary(command => command.Attribute!.Name, command => command.Type);
    }
}
