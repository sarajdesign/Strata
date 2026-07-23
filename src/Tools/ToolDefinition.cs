using System.Text.Json;

namespace Studio.Tools;

public sealed record ToolDefinition(
    string Name,
    string Description,
    Dictionary<string, JsonElement> Parameters,
    List<string> Required)
{
    public JsonElement ToJsonSchema()
    {
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(new
        {
            type = "function",
            function = new
            {
                name = Name,
                description = Description,
                parameters = new
                {
                    type = "object",
                    properties = Parameters,
                    required = Required
                }
            }
        }));
        return doc.RootElement.Clone();
    }
}
