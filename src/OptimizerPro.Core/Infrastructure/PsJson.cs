using System.Text.Json;

namespace OptimizerPro.Core.Infrastructure;

/// <summary>Parses ConvertTo-Json output, which may be a single object or an array.</summary>
public static class PsJson
{
    public static List<T> ParseList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<T>();
        var text = json.Trim();
        if (text is "null" or "{}") return new List<T>();
        try
        {
            if (text.StartsWith('['))
            {
                return JsonSerializer.Deserialize<List<T>>(text, Json.CompactOptions) ?? new List<T>();
            }

            var single = JsonSerializer.Deserialize<T>(text, Json.CompactOptions);
            return single is null ? new List<T>() : new List<T> { single };
        }
        catch
        {
            return new List<T>();
        }
    }
}
