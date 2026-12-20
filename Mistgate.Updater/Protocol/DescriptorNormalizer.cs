using Google.Protobuf.Reflection;

namespace Mistgate.Updater.Protocol;

/// <summary>A copy of a file descriptor without the parts that do not change the wire format: options, JSON names and source info.</summary>
public static class DescriptorNormalizer
{
    public static FileDescriptorProto Normalize(FileDescriptorProto file)
    {
        var copy = file.Clone();
        copy.Options = null;
        copy.SourceCodeInfo = null;

        foreach (var message in copy.MessageType)
        {
            Normalize(message);
        }

        foreach (var enumType in copy.EnumType)
        {
            Normalize(enumType);
        }

        foreach (var service in copy.Service)
        {
            service.Options = null;
            foreach (var method in service.Method)
            {
                method.Options = null;
            }
        }

        return copy;
    }

    private static void Normalize(DescriptorProto message)
    {
        message.Options = null;

        foreach (var field in message.Field.Concat(message.Extension))
        {
            field.Options = null;
            field.ClearJsonName();
        }

        foreach (var oneof in message.OneofDecl)
        {
            oneof.Options = null;
        }

        foreach (var nested in message.NestedType)
        {
            Normalize(nested);
        }

        foreach (var enumType in message.EnumType)
        {
            Normalize(enumType);
        }
    }

    private static void Normalize(EnumDescriptorProto enumType)
    {
        enumType.Options = null;

        foreach (var value in enumType.Value)
        {
            value.Options = null;
        }
    }
}
