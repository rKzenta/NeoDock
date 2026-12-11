using System.Text.Json.Serialization;

namespace NeoDock.Core;

[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(AppConfig))]
[JsonSerializable(typeof(DockConfig))]
public partial class ConfigJsonContext : JsonSerializerContext;
