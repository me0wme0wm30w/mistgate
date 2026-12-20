using System.Reflection;
using Mistgate.Config;

namespace Mistgate.Game.Settings;

/// <summary>
/// Reads and writes a setting on a <see cref="ServerConfig"/> by its property path ("PkAggressorSeconds",
/// "Developer.GamemasterCommands").
/// </summary>
public static class GameSettingAccessor
{
    public static Type TypeOf(string key) => Resolve(new ServerConfig(), key).Property.PropertyType;

    public static object? Read(ServerConfig config, string key)
    {
        var (owner, property) = Resolve(config, key);

        return property.GetValue(owner);
    }

    /// <summary>Replace the value; a list or map is always a new instance, so caches built from the old one notice.</summary>
    public static void Write(ServerConfig config, string key, object? value)
    {
        var (owner, property) = Resolve(config, key);

        property.SetValue(owner, value);
    }

    private static (object Owner, PropertyInfo Property) Resolve(ServerConfig config, string key)
    {
        object owner = config;
        var names = key.Split('.');

        for (var i = 0; i < names.Length - 1; i++)
        {
            owner = PropertyOf(owner, names[i]).GetValue(owner)
                ?? throw new InvalidOperationException($"setting {key}: section {names[i]} is missing");
        }

        return (owner, PropertyOf(owner, names[^1]));
    }

    private static PropertyInfo PropertyOf(object owner, string name)
    {
        return owner.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"{owner.GetType().Name} has no setting {name}");
    }
}
