using System.Net;
using System.Text;

namespace ApiIntegrationTests.Infrastructure;

internal sealed class AiStubHandler : HttpMessageHandler
{
    private HttpStatusCode _statusCode = HttpStatusCode.OK;
    private string _response = """
        {"summary":"The warning rate increased across consecutive windows.","hypotheses":["A gradual mechanical degradation may be occurring."],"recommendedChecks":["Inspect vibration sensor readings."],"dataLimitations":[]}
        """;

    public void SetResponse(string response) => _response = response;
    public void SetStatusCode(HttpStatusCode statusCode) => _statusCode = statusCode;

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(new HttpResponseMessage(_statusCode)
        {
            Content = new StringContent(_response, Encoding.UTF8, "application/json")
        });
    }
}
