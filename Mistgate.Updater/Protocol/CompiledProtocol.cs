using System.Reflection;
using Google.Protobuf;
using Google.Protobuf.Reflection;
using Mistgate.Protocol;

namespace Mistgate.Updater.Protocol;

/// <summary>The protocol definitions the server was built with: the file descriptor of every generated protobuf file in the protocol assembly.</summary>
public static class CompiledProtocol
{
    public static IReadOnlyDictionary<string, FileDescriptorProto> Load()
    {
        var files = new Dictionary<string, FileDescriptorProto>(StringComparer.Ordinal);

        foreach (var type in typeof(PacketType).Assembly.GetTypes())
        {
            var property = type.GetProperty("Descriptor", BindingFlags.Public | BindingFlags.Static);
            if (property?.PropertyType != typeof(FileDescriptor))
            {
                continue;
            }

            var file = (FileDescriptor)property.GetValue(null)!;
            files[file.Name] = FileDescriptorProto.Parser.ParseFrom(file.SerializedData);
        }

        return files;
    }
}
