using System.Threading.Channels;

namespace backend.Services;

public sealed class EarlyWarningReportQueue
{
    private readonly Channel<string> _channel = Channel.CreateUnbounded<string>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public bool Enqueue(string reportId) => _channel.Writer.TryWrite(reportId);

    public IAsyncEnumerable<string> ReadAllAsync(CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}
