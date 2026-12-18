using System.Net;
using System.Text;

namespace ApiIntegrationTests.Infrastructure;

internal sealed class OllamaStubHandler : HttpMessageHandler
{
    private HttpStatusCode _statusCode = HttpStatusCode.OK;
    private string _response = """{"message":{"content":"Stub reply"}}""";
    private TimeSpan _delay;

    public void SetResponse(string response) => _response = response;
    public void SetStatusCode(HttpStatusCode statusCode) => _statusCode = statusCode;
    public void SetDelay(TimeSpan delay) => _delay = delay;
    public void Reset()
    {
        _statusCode = HttpStatusCode.OK;
        _response = """{"message":{"content":"Stub reply"}}""";
        _delay = TimeSpan.Zero;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_delay > TimeSpan.Zero)
            await Task.Delay(_delay, cancellationToken);

        return new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_response, Encoding.UTF8, "application/json")
        };
    }
}
