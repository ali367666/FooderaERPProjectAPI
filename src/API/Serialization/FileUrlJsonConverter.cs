using System.Text.Json;
using System.Text.Json.Serialization;
using Infrastructure.Services;

namespace API.Serialization;

/// <summary>
/// Gives every stored file link in a response the address it is reachable at now. Doing it here covers all pictures
/// (menu, avatars, logos, products, attachments) without each query having to remember it.
/// </summary>
public class FileUrlJsonConverter : JsonConverter<string>
{
    private readonly FileAddress _address;

    public FileUrlJsonConverter(FileAddress address)
    {
        _address = address;
    }

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString();

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WriteStringValue(_address.Current(value));

    // Dictionaries keyed by text go through the converter too; their keys stay as they are.
    public override string ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.GetString()!;

    public override void WriteAsPropertyName(Utf8JsonWriter writer, string value, JsonSerializerOptions options) =>
        writer.WritePropertyName(value);
}
