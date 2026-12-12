using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace VSRtool.Models;

public class RestServicePayload
{
    [JsonPropertyName("func")]
    public string Func { get; set; } = string.Empty;

    [JsonPropertyName("params")]
    public List<object?> Params { get; set; } = new();

    [JsonPropertyName("options")]
    public List<QueryOption>? Options { get; set; }

    [JsonPropertyName("fcode")]
    public string Fcode { get; set; } = string.Empty;

    [JsonPropertyName("uuid")]
    public string Uuid { get; set; } = string.Empty;
}

public class QueryOption
{
    [JsonPropertyName("name")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Name { get; set; }

    [JsonPropertyName("type")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Type { get; set; }

    [JsonPropertyName("value")]
    public object? Value { get; set; }
}
