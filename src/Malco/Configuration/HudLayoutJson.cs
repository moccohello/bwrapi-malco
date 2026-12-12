using System.Text.Json.Serialization;

namespace Malco.Configuration
{
    [JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true, WriteIndented = true)]
    [JsonSerializable(typeof(HudLayoutConfig))]
    internal sealed partial class HudLayoutJson : JsonSerializerContext
    {
    }
}
