using System.Net;
using System.Text;

namespace ApiIntegrationTests.Infrastructure;

internal sealed class OllamaStubHandler : HttpMessageHandler
{
    private HttpStatusCode _statusCode = HttpStatusCode.OK;
    private string _response = """{"message":{"content":"Stub reply"}}""";

    public void SetResponse(string response) => _response = response;
    public void SetStatusCode(HttpStatusCode statusCode) => _statusCode = statusCode;
    public void Reset()
    {
        _statusCode = HttpStatusCode.OK;
        _response = """{"message":{"content":"Stub reply"}}""";
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromResult(new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_response, Encoding.UTF8, "application/json")
        });
}
