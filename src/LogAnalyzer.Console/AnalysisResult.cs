using System.Text.Json;
using System.Text.Json.Serialization;

public class AnalysisResult
{
    [JsonPropertyName("problem_summary")]
    public string? ProblemSummary { get; set; }

    [JsonPropertyName("detailed_analysis")]
    public string? DetailedAnalysis { get; set; }

    [JsonPropertyName("suggested_solution")]
    [JsonConverter(typeof(StringOrArrayConverter))]
    public string? SuggestedSolution { get; set; }

    [JsonPropertyName("confidence_score")]
    public string? ConfidenceScore { get; set; }

    [JsonPropertyName("team_to_contact")]
    public string? TeamToContact { get; set; }
}

/// <summary>
/// Accepts either a plain JSON string or a JSON array of strings and
/// normalizes both into a single newline-joined string. Some models
/// return step-by-step instructions as an array instead of one string,
/// even when the prompt asks for a string.
/// </summary>
public class StringOrArrayConverter : JsonConverter<string?>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            return reader.GetString();
        }

        if (reader.TokenType == JsonTokenType.StartArray)
        {
            var items = new List<string>();
            while (reader.Read() && reader.TokenType != JsonTokenType.EndArray)
            {
                if (reader.TokenType == JsonTokenType.String)
                {
                    string? item = reader.GetString();
                    if (item is not null)
                    {
                        items.Add(item);
                    }
                }
            }

            return items.Count > 0
                ? string.Join("\n", items.Select((step, i) => $"{i + 1}. {step}"))
                : null;
        }

        if (reader.TokenType == JsonTokenType.Null)
        {
            return null;
        }

        throw new JsonException($"Unexpected token {reader.TokenType} when reading a string or string array.");
    }

    public override void Write(Utf8JsonWriter writer, string? value, JsonSerializerOptions options)
    {
        if (value is null)
        {
            writer.WriteNullValue();
        }
        else
        {
            writer.WriteStringValue(value);
        }
    }
}