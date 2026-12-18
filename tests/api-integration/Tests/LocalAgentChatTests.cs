using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ApiIntegrationTests.Infrastructure;

namespace ApiIntegrationTests.Tests;

[Collection(ApiTestCollection.Name)]
public sealed class LocalAgentChatTests(ApiTestFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    public Task InitializeAsync() => factory.ResetStateAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Chat_RemovesThinkBlockAndReturnsReply()
    {
        factory.OllamaStub.SetResponse("""{"message":{"content":"<think>private reasoning</think>Agent reply."}}""");

        var response = await _client.PostAsJsonAsync("/api/chat", new
        {
            messages = new[] { new { role = "user", content = "Show status" } }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Agent reply.", body.RootElement.GetProperty("reply").GetString());
    }

    [Fact]
    public async Task Chat_RemovesReasoningPrefixWhenOnlyClosingThinkTagIsPresent()
    {
        factory.OllamaStub.SetResponse("""{"message":{"content":"Let me reason through this in English.\n</think>  Odpowiedź po polsku."}}""");

        var response = await _client.PostAsJsonAsync("/api/chat", new
        {
            messages = new[] { new { role = "user", content = "Pytanie" } }
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("Odpowiedź po polsku.", body.RootElement.GetProperty("reply").GetString());
    }

    [Theory]
    [InlineData("{\"messages\":[]} ")]
    [InlineData("{\"messages\":null}")]
    [InlineData("{\"messages\":[null]}")]
    [InlineData("{\"messages\":[{\"role\":\"system\",\"content\":\"x\"}]}")]
    [InlineData("{\"messages\":[{\"role\":\"user\",\"content\":\"\"}]}")]
    [InlineData("""{"messages":[{"role":"user","content":"   "}]}""")]
    [InlineData("{\"messages\":[{\"role\":\"assistant\",\"content\":\"x\"}]}")]
    public async Task Chat_RejectsInvalidHistory(string json)
    {
        var response = await _client.PostAsync("/api/chat",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("null")]
    [InlineData("\"invalid\"")]
    [InlineData("{")]
    public async Task Chat_MapsNonObjectOrMalformedOllamaJsonTo503(string responseJson)
    {
        factory.OllamaStub.SetResponse(responseJson);

        var response = await _client.PostAsJsonAsync("/api/chat", new
        {
            messages = new[] { new { role = "user", content = "Show status" } }
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-json")]
    public async Task Chat_RejectsEmptyOrMalformedRequestJson(string json)
    {
        var response = await _client.PostAsync("/api/chat",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.StartsWith("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Chat_RejectsHistoryOverMessageLimit()
    {
        var messages = Enumerable.Range(0, 31)
            .Select(i => new { role = i % 2 == 0 ? "assistant" : "user", content = "x" })
            .ToArray();
        messages[^1] = new { role = "user", content = "x" };

        var response = await _client.PostAsJsonAsync("/api/chat", new { messages });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.StartsWith("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Chat_RejectsMessageOverCharacterLimit()
    {
        var response = await _client.PostAsJsonAsync("/api/chat", new
        {
            messages = new[] { new { role = "user", content = new string('x', 4001) } }
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Chat_MapsMalformedOllamaPayloadTo503()
    {
        factory.OllamaStub.SetResponse("{\"message\":{}}");

        var response = await _client.PostAsJsonAsync("/api/chat", new
        {
            messages = new[] { new { role = "user", content = "Show status" } }
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Chat_MapsOllamaHttpFailureTo503()
    {
        factory.OllamaStub.SetStatusCode(HttpStatusCode.InternalServerError);

        var response = await _client.PostAsJsonAsync("/api/chat", new
        {
            messages = new[] { new { role = "user", content = "Show status" } }
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Chat_MapsOllamaTimeoutTo503()
    {
        factory.OllamaStub.SetDelay(TimeSpan.FromSeconds(2));

        var response = await _client.PostAsJsonAsync("/api/chat", new
        {
            messages = new[] { new { role = "user", content = "Show status" } }
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }
}
