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

    [Theory]
    [InlineData("{\"messages\":[]} ")]
    [InlineData("{\"messages\":[{\"role\":\"system\",\"content\":\"x\"}]}")]
    [InlineData("{\"messages\":[{\"role\":\"user\",\"content\":\"\"}]}")]
    public async Task Chat_RejectsInvalidHistory(string json)
    {
        var response = await _client.PostAsync("/api/chat",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"));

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
}
