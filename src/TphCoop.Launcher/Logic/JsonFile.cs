using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace TphCoop.Launcher.Logic;

/// <summary>Reads and writes the launcher's own small files.</summary>
internal static class JsonFile
{
    public static byte[] Write<T>(T value)
    {
        using var memory = new MemoryStream();
        using (var writer = JsonReaderWriterFactory.CreateJsonWriter(memory, new UTF8Encoding(false), ownsStream: false, indent: true, "  "))
        {
            new DataContractJsonSerializer(typeof(T)).WriteObject(writer, value);
        }

        return memory.ToArray();
    }

    /// <summary>Returns null when the text is damaged or something else.</summary>
    public static T? Read<T>(byte[] content)
        where T : class
    {
        try
        {
            using var memory = new MemoryStream(content);
            return new DataContractJsonSerializer(typeof(T)).ReadObject(memory) as T;
        }
        catch (SerializationException)
        {
            return null;
        }
    }
}
