using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using backend.Options;
using Microsoft.Extensions.Options;

namespace backend.Services;

public sealed record AiReportContent(string Summary, List<string> Hypotheses,
    List<string> RecommendedChecks, List<string> DataLimitations);

public sealed class AiReportsService(HttpClient http, IOptions<AiOptions> options)
{
    private readonly AiOptions _options = options.Value;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.Endpoint) &&
        !string.IsNullOrWhiteSpace(_options.Model) && !string.IsNullOrWhiteSpace(_options.ApiKey);

    public async Task<AiReportContent> GenerateAsync(object evidence, CancellationToken cancellationToken)
    {
        if (!IsConfigured) throw new InvalidOperationException("AI provider configuration is incomplete.");

        using var request = new HttpRequestMessage(HttpMethod.Post, _options.Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);
        request.Content = new StringContent(JsonSerializer.Serialize(new
        {
            model = _options.Model,
            messages = new object[]
            {
                new { role = "system", content = "Return only a JSON object with exactly these properties: summary (string), hypotheses (array of strings), recommendedChecks (array of strings), dataLimitations (array of strings). Use only supplied evidence. Do not output or alter metrics, timestamps, identifiers, or event references. Clearly phrase hypotheses as uncertain possibilities. If status is INSUFFICIENT_DATA, state that degradation is not confirmed and explain that baseline history is insufficient." },
                new { role = "user", content = JsonSerializer.Serialize(evidence, JsonOptions) }
            },
            response_format = new { type = "json_object" }
        }, JsonOptions), Encoding.UTF8, "application/json");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 1, 300)));
        using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadAsStringAsync(timeout.Token);
        if (body.Length > 64_000) throw new JsonException("AI response exceeds allowed size.");

        using var outer = JsonDocument.Parse(body);
        var content = outer.RootElement;
        if (content.TryGetProperty("choices", out var choices))
        {
            var raw = choices[0].GetProperty("message").GetProperty("content").GetString();
            if (string.IsNullOrWhiteSpace(raw)) throw new JsonException("AI returned empty content.");
            content = JsonDocument.Parse(raw).RootElement.Clone();
        }

        return Validate(content);
    }

    private static AiReportContent Validate(JsonElement json)
    {
        if (json.ValueKind != JsonValueKind.Object) throw new JsonException("Expected a JSON object.");
        var allowed = new HashSet<string>(["summary", "hypotheses", "recommendedChecks", "dataLimitations"], StringComparer.Ordinal);
        foreach (var property in json.EnumerateObject())
            if (!allowed.Contains(property.Name)) throw new JsonException($"Unexpected field '{property.Name}'.");
        if (json.EnumerateObject().Count() != allowed.Count) throw new JsonException("AI response is missing required fields.");

        var summary = ReadString(json, "summary", 3000);
        var hypotheses = ReadArray(json, "hypotheses");
        var checks = ReadArray(json, "recommendedChecks");
        var limitations = ReadArray(json, "dataLimitations");
        return new AiReportContent(summary, hypotheses, checks, limitations);
    }

    private static string ReadString(JsonElement json, string name, int maxLength)
    {
        var value = json.GetProperty(name);
        if (value.ValueKind != JsonValueKind.String) throw new JsonException($"'{name}' must be a string.");
        var text = value.GetString()!.Trim();
        if (text.Length == 0 || text.Length > maxLength) throw new JsonException($"'{name}' has invalid length.");
        return text;
    }

    private static List<string> ReadArray(JsonElement json, string name)
    {
        var value = json.GetProperty(name);
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() > 10)
            throw new JsonException($"'{name}' must be an array with at most 10 entries.");
        return value.EnumerateArray().Select(item =>
        {
            if (item.ValueKind != JsonValueKind.String) throw new JsonException($"'{name}' entries must be strings.");
            var text = item.GetString()!.Trim();
            if (text.Length == 0 || text.Length > 1000) throw new JsonException($"'{name}' entry has invalid length.");
            return text;
        }).ToList();
    }
}
